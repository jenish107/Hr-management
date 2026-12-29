<?php

namespace App\Services;

use App\Models\AttendanceCorrection;
use App\Models\AttendanceRecord;
use App\Models\Department;
use App\Models\Employee;
use App\Models\OfficeLocation;
use App\Models\ShiftDefinition;
use App\Models\User;
use Carbon\Carbon;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Database\QueryException;
use Illuminate\Support\Collection;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Str;

class AttendanceService
{
    public function __construct()
    {
        $this->ensureDefaults();
    }

    public function scopedEmployeeIds(User $user): ?array
    {
        if (in_array($user->role, ['HR', 'SuperAdmin'], true)) {
            return null;
        }

        $ownId = $this->ownEmployeeId($user);
        if (in_array($user->role, ['Manager', 'TeamLeader'], true)) {
            $departmentId = $user->department_id
                ?? ($ownId === null ? null : Employee::query()->whereKey($ownId)->value('department_id'));

            return $departmentId === null
                ? []
                : Employee::query()->where('department_id', $departmentId)->pluck('id')->map(fn ($id): int => (int) $id)->all();
        }

        return $ownId === null ? [] : [$ownId];
    }

    public function ownEmployeeId(User $user): ?int
    {
        if ($user->employee_id !== null) {
            return (int) $user->employee_id;
        }

        $id = Employee::query()
            ->whereRaw('LOWER(email) = ?', [Str::lower(trim($user->email))])
            ->value('id');

        return $id === null ? null : (int) $id;
    }

    public function ensureEmployee(User $user): ?Employee
    {
        if (blank($user->email)) {
            return null;
        }

        return DB::transaction(function () use ($user): Employee {
            $email = Str::lower(trim($user->email));
            $employee = Employee::query()
                ->whereRaw('LOWER(email) = ?', [$email])
                ->lockForUpdate()
                ->first();
            if ($employee === null && $user->employee_id !== null) {
                $employee = Employee::query()->find($user->employee_id);
            }
            if ($employee === null) {
                $department = Department::query()->orderBy('id')->first();
                if ($department === null) {
                    $department = Department::query()->create([
                        'name' => 'General',
                        'code' => 'GEN',
                    ]);
                }

                $names = preg_split('/\s+/', trim($user->full_name ?? 'Employee'), 2) ?: ['Employee'];
                $nextId = ((int) Employee::query()->max('id')) + 1;
                do {
                    $code = 'EMP-'.str_pad((string) $nextId, 4, '0', STR_PAD_LEFT);
                    $nextId++;
                } while (Employee::query()->where('employee_code', $code)->exists());

                $employee = Employee::query()->create([
                    'employee_code' => $code,
                    'first_name' => $names[0] ?: 'Employee',
                    'last_name' => $names[1] ?? '',
                    'email' => $email,
                    'job_title' => 'Employee',
                    'department_id' => $department->id,
                    'location' => 'Headquarters',
                    'hire_date' => now()->toDateString(),
                    'status' => 'Active',
                ]);
            }
            if ($user->employee_id !== $employee->id) {
                $user->forceFill(['employee_id' => $employee->id])->save();
            }

            return $employee;
        });
    }

    public function queryAttendance(array $filters, ?array $scopedIds = null): Builder
    {
        $this->ensureDefaults();
        $query = AttendanceRecord::query()->with(['employee.department']);

        if ($scopedIds !== null) {
            $query->whereIn('employee_id', $scopedIds);
        }
        if (! empty($filters['date'])) {
            $query->whereDate('date', $filters['date']);
        }
        if (! empty($filters['startDate'])) {
            $query->whereDate('date', '>=', $filters['startDate']);
        }
        if (! empty($filters['endDate'])) {
            $query->whereDate('date', '<=', $filters['endDate']);
        }
        if (! empty($filters['employeeId'])) {
            $query->where('employee_id', $filters['employeeId']);
        }
        if (! empty($filters['departmentId'])) {
            $query->whereHas('employee', fn (Builder $employees) => $employees->where('department_id', $filters['departmentId']));
        }
        if (! empty($filters['status'])) {
            $query->where('status', $filters['status']);
        }

        return $query->orderByDesc('date')->orderByDesc('id');
    }

    public function recordAttendance(array $data): AttendanceRecord
    {
        return DB::transaction(function () use ($data): AttendanceRecord {
            $record = AttendanceRecord::query()
                ->where('employee_id', $data['employeeId'])
                ->whereDate('date', $data['date'])
                ->lockForUpdate()
                ->first();

            if ($record === null) {
                $record = new AttendanceRecord([
                    'employee_id' => $data['employeeId'],
                    'date' => $data['date'],
                ]);
            }

            $record->fill([
                'check_in_time' => $data['checkInTime'] ?? null,
                'check_out_time' => $data['checkOutTime'] ?? null,
                'status' => $data['status'] ?? 'Present',
                'notes' => trim($data['notes'] ?? ''),
            ]);
            $record->save();

            return $record->load('employee.department');
        });
    }

    public function deleteAttendance(int $id): bool
    {
        return AttendanceRecord::query()->whereKey($id)->delete() > 0;
    }

    public function checkIn(int $employeeId, array $request): array
    {
        $employee = Employee::query()->with('department')->find($employeeId);
        if ($employee === null) {
            return ['error' => 'Employee record not found.', 'status' => 404];
        }

        return DB::transaction(function () use ($employee, $request): array {
            [$localNow, $timezone] = $this->companyNow();
            $today = $localNow->toDateString();
            $record = AttendanceRecord::query()
                ->where('employee_id', $employee->id)
                ->whereDate('date', $today)
                ->lockForUpdate()
                ->first();
            if ($record !== null && filled($record->check_in_time)) {
                return ['error' => 'You have already checked in today.', 'status' => 409];
            }

            $location = $this->verifyLocation($request);
            if (($request['method'] ?? 'Web') === 'GPS' && $location['verificationStatus'] !== 'Verified') {
                return ['error' => $location['failureReason'] ?? 'GPS verification failed.', 'status' => 400];
            }

            $shift = $this->resolveShift($employee);
            $isLate = false;
            $lateBy = 0;
            if ($shift !== null && ! $shift->is_flexible) {
                try {
                    $shiftStart = Carbon::createFromFormat('H:i', $shift->start_time, $timezone);
                    $graceTime = $shiftStart->copy()->addMinutes($shift->grace_period_minutes);
                    if ($localNow->greaterThan($graceTime)) {
                        $isLate = true;
                        $lateBy = max(0, (int) $shiftStart->diffInMinutes($localNow, false));
                    }
                } catch (\Throwable) {
                    // Invalid legacy shift times should not prevent a check-in.
                }
            }

            $method = $request['method'] ?? 'Web';
            $record ??= new AttendanceRecord([
                'employee_id' => $employee->id,
                'date' => $today,
            ]);
            $record->fill([
                'check_in_time' => $localNow->format('H:i'),
                'check_in_utc' => Carbon::now('UTC'),
                'timezone' => $timezone,
                'method' => $method,
                'shift_id' => $shift?->id,
                'shift_name' => $shift?->name,
                'is_late' => $isLate,
                'late_by_minutes' => $lateBy,
                'check_in_location' => $location,
                'status' => $method === 'Remote' ? 'Remote' : ($isLate ? 'Late' : 'Present'),
                'notes' => trim($request['notes'] ?? ''),
            ]);
            try {
                $record->save();
            } catch (QueryException $exception) {
                if ($this->isUniqueConstraintViolation($exception)) {
                    return ['error' => 'Duplicate check-in prevented. You have already checked in today.', 'status' => 409];
                }
                throw $exception;
            }

            return ['record' => $record->load('employee.department')];
        });
    }

    public function checkOut(int $employeeId, array $request): array
    {
        $employee = Employee::query()->with('department')->find($employeeId);
        if ($employee === null) {
            return ['error' => 'Employee record not found.', 'status' => 404];
        }

        return DB::transaction(function () use ($employee, $request): array {
            [$localNow] = $this->companyNow();
            $record = AttendanceRecord::query()
                ->where('employee_id', $employee->id)
                ->whereDate('date', $localNow->toDateString())
                ->lockForUpdate()
                ->first();
            if ($record === null || blank($record->check_in_time)) {
                return ['error' => 'Cannot check out before checking in today.', 'status' => 400];
            }
            if (filled($record->check_out_time)) {
                return ['error' => 'You have already checked out today.', 'status' => 409];
            }

            $location = $this->verifyLocation($request);
            if (($request['method'] ?? 'Web') === 'GPS' && $location['verificationStatus'] !== 'Verified') {
                return ['error' => $location['failureReason'] ?? 'GPS verification failed.', 'status' => 400];
            }

            $utcNow = Carbon::now('UTC');
            $breaks = $record->breaks ?? [];
            foreach ($breaks as &$break) {
                if (empty($break['endUtc'])) {
                    $break['endUtc'] = $utcNow->toISOString();
                    $break['durationMinutes'] = max(0, (int) Carbon::parse($break['startUtc'])->diffInMinutes($utcNow, false));
                }
            }
            unset($break);
            $breakMinutes = array_sum(array_map(fn (array $break): int => (int) ($break['durationMinutes'] ?? 0), $breaks));
            $startUtc = $record->check_in_utc ?? $utcNow;
            $elapsedMinutes = max(0, (int) $startUtc->diffInMinutes($utcNow, false));
            $workedMinutes = max(0, $elapsedMinutes - $breakMinutes);

            $shift = $record->shift_id === null
                ? $this->resolveShift($employee)
                : ShiftDefinition::query()->find($record->shift_id);
            $fullDayMinutes = (int) round(($shift?->full_day_hours ?? 8) * 60);
            $halfDayMinutes = (int) round(($shift?->half_day_hours_threshold ?? 4) * 60);
            $status = $workedMinutes > 0 && $workedMinutes < $halfDayMinutes ? 'HalfDay' : $record->status;

            $record->fill([
                'check_out_time' => $localNow->format('H:i'),
                'check_out_utc' => $utcNow,
                'breaks' => $breaks,
                'total_break_minutes' => $breakMinutes,
                'worked_minutes' => $workedMinutes,
                'overtime_minutes' => max(0, $workedMinutes - $fullDayMinutes),
                'check_out_location' => $location,
                'status' => $status,
            ])->save();

            return ['record' => $record->load('employee.department')];
        });
    }

    public function startBreak(int $employeeId, string $label): array
    {
        $record = $this->todayRecord($employeeId);
        if ($record === null || blank($record->check_in_time) || filled($record->check_out_time)) {
            return ['error' => 'Breaks can only be started during an active check-in.', 'status' => 400];
        }
        if (collect($record->breaks ?? [])->contains(fn (array $break): bool => empty($break['endUtc']))) {
            return ['error' => 'You already have an active break in progress.', 'status' => 409];
        }

        $breaks = $record->breaks ?? [];
        $breaks[] = [
            'label' => blank($label) ? 'Break' : trim($label),
            'startUtc' => Carbon::now('UTC')->toISOString(),
            'endUtc' => null,
            'durationMinutes' => 0,
        ];
        $record->forceFill(['breaks' => $breaks])->save();

        return ['record' => $record->load('employee.department')];
    }

    public function endBreak(int $employeeId): array
    {
        $record = $this->todayRecord($employeeId);
        if ($record === null) {
            return ['error' => 'No active attendance record found for today.', 'status' => 404];
        }

        $breaks = $record->breaks ?? [];
        $openIndex = null;
        foreach (array_reverse(array_keys($breaks)) as $index) {
            if (empty($breaks[$index]['endUtc'])) {
                $openIndex = $index;
                break;
            }
        }
        if ($openIndex === null) {
            return ['error' => 'No active break to end.', 'status' => 400];
        }

        $now = Carbon::now('UTC');
        $breaks[$openIndex]['endUtc'] = $now->toISOString();
        $breaks[$openIndex]['durationMinutes'] = max(0, (int) Carbon::parse($breaks[$openIndex]['startUtc'])->diffInMinutes($now, false));
        $record->forceFill([
            'breaks' => $breaks,
            'total_break_minutes' => array_sum(array_map(fn (array $break): int => (int) ($break['durationMinutes'] ?? 0), $breaks)),
        ])->save();

        return ['record' => $record->load('employee.department')];
    }

    public function recordSelf(User $user): array
    {
        if (blank($user->email)) {
            return ['error' => 'User email claim is missing.', 'status' => 401];
        }

        return DB::transaction(function () use ($user): array {
            $employee = $this->ensureEmployee($user);
            if ($employee === null) {
                return ['error' => 'User email claim is missing.', 'status' => 401];
            }

            [$localNow] = $this->companyNow();
            $record = AttendanceRecord::query()
                ->where('employee_id', $employee->id)
                ->whereDate('date', $localNow->toDateString())
                ->lockForUpdate()
                ->first();
            $action = 'AlreadyCompleted';
            if ($record === null) {
                $record = AttendanceRecord::query()->create([
                    'employee_id' => $employee->id,
                    'date' => $localNow->toDateString(),
                    'check_in_time' => $localNow->format('H:i'),
                    'status' => 'Present',
                    'notes' => 'Self check-in',
                ]);
                $action = 'CheckedIn';
            } elseif (blank($record->check_out_time)) {
                $record->forceFill(['check_out_time' => $localNow->format('H:i')])->save();
                $action = 'CheckedOut';
            }

            return ['action' => $action, 'record' => $record->load('employee.department')];
        });
    }

    public function offices(): Collection
    {
        $this->ensureDefaults();

        return OfficeLocation::query()->orderBy('id')->get();
    }

    public function createOffice(array $data): OfficeLocation
    {
        $this->ensureDefaults();

        return OfficeLocation::query()->create($this->officeAttributes($data));
    }

    public function updateOffice(int $id, array $data): ?OfficeLocation
    {
        $office = OfficeLocation::query()->find($id);
        if ($office === null) {
            return null;
        }
        $office->update($this->officeAttributes($data));

        return $office->refresh();
    }

    public function deleteOffice(int $id): bool
    {
        return OfficeLocation::query()->whereKey($id)->delete() > 0;
    }

    public function shifts(): Collection
    {
        $this->ensureDefaults();

        return ShiftDefinition::query()->orderBy('id')->get();
    }

    public function createShift(array $data): array
    {
        $data['code'] = Str::upper(trim($data['code']));
        if (ShiftDefinition::query()->where('code', $data['code'])->exists()) {
            return ['error' => "Shift code '{$data['code']}' already exists.", 'status' => 409];
        }

        return ['shift' => ShiftDefinition::query()->create($this->shiftAttributes($data))];
    }

    public function updateShift(int $id, array $data): array
    {
        $shift = ShiftDefinition::query()->find($id);
        if ($shift === null) {
            return ['shift' => null];
        }
        $data['code'] = Str::upper(trim($data['code']));
        if (ShiftDefinition::query()->where('code', $data['code'])->whereKeyNot($id)->exists()) {
            return ['error' => "Shift code '{$data['code']}' is already in use.", 'status' => 409];
        }
        $shift->update($this->shiftAttributes($data));

        return ['shift' => $shift->refresh()];
    }

    public function deleteShift(int $id): bool
    {
        return ShiftDefinition::query()->whereKey($id)->delete() > 0;
    }

    public function corrections(?array $scopedIds): Collection
    {
        $query = AttendanceCorrection::query()->with(['employee.department'])->orderByDesc('created_at');
        if ($scopedIds !== null) {
            $query->whereIn('employee_id', $scopedIds);
        }

        return $query->get();
    }

    public function createCorrection(int $employeeId, array $data): AttendanceCorrection
    {
        $recordId = AttendanceRecord::query()
            ->where('employee_id', $employeeId)
            ->whereDate('date', $data['date'])
            ->value('id');

        return AttendanceCorrection::query()->create([
            'employee_id' => $employeeId,
            'attendance_record_id' => $recordId,
            'date' => $data['date'],
            'requested_check_in_time' => $data['requestedCheckInTime'] ?? null,
            'requested_check_out_time' => $data['requestedCheckOutTime'] ?? null,
            'requested_status' => $data['requestedStatus'] ?? 'Present',
            'reason' => trim($data['reason']),
            'supporting_document_url' => isset($data['supportingDocumentUrl']) ? trim($data['supportingDocumentUrl']) : null,
            'status' => 'Pending',
        ]);
    }

    public function reviewCorrection(int $id, array $data, User $reviewer): array
    {
        return DB::transaction(function () use ($id, $data, $reviewer): array {
            $correction = AttendanceCorrection::query()->whereKey($id)->lockForUpdate()->first();
            if ($correction === null) {
                return ['correction' => null];
            }
            if ($correction->status !== 'Pending') {
                return ['error' => "Correction request is already {$correction->status}.", 'status' => 409];
            }

            $correction->fill([
                'status' => $data['status'],
                'reviewed_by_user_id' => $reviewer->id,
                'reviewed_by_name' => $reviewer->full_name ?: 'Approver',
                'reviewer_comment' => isset($data['reviewerComment']) ? trim($data['reviewerComment']) : null,
                'reviewed_at_utc' => Carbon::now('UTC'),
            ])->save();

            if ($data['status'] === 'Approved') {
                $record = AttendanceRecord::query()->firstOrNew([
                    'employee_id' => $correction->employee_id,
                    'date' => $correction->date->toDateString(),
                ]);
                $record->fill([
                    'check_in_time' => $correction->requested_check_in_time,
                    'check_out_time' => $correction->requested_check_out_time,
                    'status' => $correction->requested_status,
                    'notes' => Str::limit('Correction approved: '.$correction->reason, 200, ''),
                ])->save();
                $correction->attendance_record_id = $record->id;
                $correction->save();
            }

            return ['correction' => $correction->load('employee.department')];
        });
    }

    private function todayRecord(int $employeeId): ?AttendanceRecord
    {
        [$localNow] = $this->companyNow();

        return AttendanceRecord::query()
            ->with(['employee.department'])
            ->where('employee_id', $employeeId)
            ->whereDate('date', $localNow->toDateString())
            ->first();
    }

    private function companyNow(): array
    {
        $timezone = DB::table('company_settings')->where('id', 1)->value('default_timezone') ?: 'UTC';
        try {
            $now = Carbon::now($timezone);
        } catch (\Throwable) {
            $timezone = 'UTC';
            $now = Carbon::now('UTC');
        }

        return [$now, $timezone];
    }

    private function resolveShift(Employee $employee): ?ShiftDefinition
    {
        $this->ensureDefaults();
        $shifts = ShiftDefinition::query()->where('is_active', true);
        if (filled($employee->team_name)) {
            $teamShift = (clone $shifts)->where('department_id', $employee->department_id)
                ->whereRaw('LOWER(COALESCE(team_name, \'\')) = ?', [Str::lower($employee->team_name)])
                ->first();
            if ($teamShift !== null) {
                return $teamShift;
            }
        }

        return (clone $shifts)->where('department_id', $employee->department_id)
            ->whereNull('team_name')
            ->first()
            ?? (clone $shifts)->where('is_default', true)->first()
            ?? $shifts->first();
    }

    private function verifyLocation(array $request): array
    {
        if (($request['method'] ?? 'Web') !== 'GPS') {
            return ['verificationStatus' => 'NotRequired'];
        }
        if (($request['permissionDenied'] ?? false) || ! isset($request['latitude'], $request['longitude'])) {
            return [
                'verificationStatus' => 'PermissionDenied',
                'verifiedAtUtc' => Carbon::now('UTC')->toISOString(),
                'failureReason' => 'Location permission denied or coordinates missing.',
            ];
        }

        $this->ensureDefaults();
        $officeQuery = OfficeLocation::query()->where('is_active', true);
        if (isset($request['officeLocationId'])) {
            $officeQuery->whereKey($request['officeLocationId']);
        }
        $office = $officeQuery->first();
        if ($office === null) {
            return [
                'latitude' => (float) $request['latitude'],
                'longitude' => (float) $request['longitude'],
                'accuracyMeters' => $request['accuracyMeters'] ?? null,
                'verificationStatus' => 'OutsideGeofence',
                'verifiedAtUtc' => Carbon::now('UTC')->toISOString(),
                'failureReason' => 'No active office location configured.',
            ];
        }
        if (isset($request['accuracyMeters']) && $request['accuracyMeters'] > $office->max_accuracy_meters) {
            return [
                'latitude' => (float) $request['latitude'],
                'longitude' => (float) $request['longitude'],
                'accuracyMeters' => (float) $request['accuracyMeters'],
                'officeLocationId' => $office->id,
                'officeName' => $office->name,
                'verificationStatus' => 'InaccurateLocation',
                'verifiedAtUtc' => Carbon::now('UTC')->toISOString(),
                'failureReason' => sprintf('GPS accuracy (%.0fm) exceeds allowed threshold (%dm).', $request['accuracyMeters'], $office->max_accuracy_meters),
            ];
        }

        $distance = $this->haversineMeters(
            (float) $request['latitude'],
            (float) $request['longitude'],
            $office->latitude,
            $office->longitude,
        );
        $withinFence = $distance <= $office->geofence_radius_meters;

        return [
            'latitude' => (float) $request['latitude'],
            'longitude' => (float) $request['longitude'],
            'accuracyMeters' => isset($request['accuracyMeters']) ? (float) $request['accuracyMeters'] : null,
            'distanceMeters' => $distance,
            'officeLocationId' => $office->id,
            'officeName' => $office->name,
            'verificationStatus' => $withinFence ? 'Verified' : 'OutsideGeofence',
            'verifiedAtUtc' => Carbon::now('UTC')->toISOString(),
            'failureReason' => $withinFence ? null : sprintf('Distance (%.0fm) exceeds geofence radius (%dm).', $distance, $office->geofence_radius_meters),
        ];
    }

    private function haversineMeters(float $lat1, float $lon1, float $lat2, float $lon2): float
    {
        $radius = 6_371_000;
        $latDelta = deg2rad($lat2 - $lat1);
        $lonDelta = deg2rad($lon2 - $lon1);
        $a = sin($latDelta / 2) ** 2
            + cos(deg2rad($lat1)) * cos(deg2rad($lat2)) * sin($lonDelta / 2) ** 2;

        return round($radius * 2 * atan2(sqrt($a), sqrt(1 - $a)), 1);
    }

    private function ensureDefaults(): void
    {
        if (! OfficeLocation::query()->exists()) {
            OfficeLocation::query()->create([
                'name' => 'Headquarters',
                'address' => '100 Main Street, Suite 400',
                'latitude' => 37.7749,
                'longitude' => -122.4194,
                'geofence_radius_meters' => 150,
                'max_accuracy_meters' => 100,
                'allow_web_attendance' => true,
                'allow_gps_attendance' => true,
                'allow_remote_attendance' => true,
                'is_active' => true,
            ]);
        }
        if (! ShiftDefinition::query()->exists()) {
            ShiftDefinition::query()->insert([
                [
                    'name' => 'General Day Shift',
                    'code' => 'DAY-09',
                    'start_time' => '09:00',
                    'end_time' => '17:30',
                    'is_overnight' => false,
                    'is_flexible' => false,
                    'grace_period_minutes' => 15,
                    'half_day_hours_threshold' => 4,
                    'full_day_hours' => 8,
                    'department_id' => null,
                    'team_name' => null,
                    'is_default' => true,
                    'is_active' => true,
                    'created_at' => now(),
                    'updated_at' => now(),
                ],
                [
                    'name' => 'Flexible Remote Shift',
                    'code' => 'FLEX-RM',
                    'start_time' => '08:00',
                    'end_time' => '20:00',
                    'is_overnight' => false,
                    'is_flexible' => true,
                    'grace_period_minutes' => 60,
                    'half_day_hours_threshold' => 4,
                    'full_day_hours' => 8,
                    'department_id' => null,
                    'team_name' => null,
                    'is_default' => false,
                    'is_active' => true,
                    'created_at' => now(),
                    'updated_at' => now(),
                ],
                [
                    'name' => 'Night Support Shift',
                    'code' => 'NIGHT-22',
                    'start_time' => '22:00',
                    'end_time' => '06:30',
                    'is_overnight' => true,
                    'is_flexible' => false,
                    'grace_period_minutes' => 15,
                    'half_day_hours_threshold' => 4,
                    'full_day_hours' => 8,
                    'department_id' => null,
                    'team_name' => null,
                    'is_default' => false,
                    'is_active' => true,
                    'created_at' => now(),
                    'updated_at' => now(),
                ],
            ]);
        }
    }

    private function officeAttributes(array $data): array
    {
        return [
            'name' => trim($data['name']),
            'address' => trim($data['address'] ?? ''),
            'latitude' => $data['latitude'],
            'longitude' => $data['longitude'],
            'geofence_radius_meters' => $data['geofenceRadiusMeters'] ?? 150,
            'max_accuracy_meters' => $data['maxAccuracyMeters'] ?? 100,
            'allow_web_attendance' => $data['allowWebAttendance'] ?? true,
            'allow_gps_attendance' => $data['allowGpsAttendance'] ?? true,
            'allow_remote_attendance' => $data['allowRemoteAttendance'] ?? true,
            'is_active' => $data['isActive'] ?? true,
        ];
    }

    private function shiftAttributes(array $data): array
    {
        return [
            'name' => trim($data['name']),
            'code' => $data['code'],
            'start_time' => $data['startTime'],
            'end_time' => $data['endTime'],
            'is_overnight' => $data['isOvernight'] ?? false,
            'is_flexible' => $data['isFlexible'] ?? false,
            'grace_period_minutes' => $data['gracePeriodMinutes'] ?? 15,
            'half_day_hours_threshold' => $data['halfDayHoursThreshold'] ?? 4,
            'full_day_hours' => $data['fullDayHours'] ?? 8,
            'department_id' => $data['departmentId'] ?? null,
            'team_name' => trim($data['teamName'] ?? ''),
            'is_default' => $data['isDefault'] ?? false,
            'is_active' => $data['isActive'] ?? true,
        ];
    }

    private function isUniqueConstraintViolation(QueryException $exception): bool
    {
        return in_array((string) $exception->getCode(), ['23000', '23505'], true);
    }
}
