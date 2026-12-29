<?php

namespace Tests\Feature;

use App\Models\AttendanceRecord;
use App\Models\Department;
use App\Models\Employee;
use App\Models\User;
use Carbon\Carbon;
use Database\Seeders\HrDefaultsSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Laravel\Sanctum\Sanctum;
use Tests\TestCase;

class AttendanceApiTest extends TestCase
{
    use RefreshDatabase;

    protected function tearDown(): void
    {
        Carbon::setTestNow();
        parent::tearDown();
    }

    public function test_check_in_break_and_checkout_preserve_calculated_fields_and_gps_privacy(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $department = $this->department();
        $employee = $this->employee($department, 'worker@example.com');
        $other = $this->employee($department, 'other@example.com');
        $user = $this->user('Employee', $employee);
        Sanctum::actingAs($user);

        $office = $this->postJson('/api/attendance/offices', [
            'name' => 'Office',
            'address' => 'Main Street',
            'latitude' => 37.7749,
            'longitude' => -122.4194,
            'geofenceRadiusMeters' => 200,
            'maxAccuracyMeters' => 100,
        ]);
        $office->assertForbidden();

        $this->postJson('/api/attendance/check-in', [
            'method' => 'GPS',
            'latitude' => 0,
            'longitude' => 0,
            'accuracyMeters' => 10,
        ])->assertBadRequest();

        $hr = $this->user('HR');
        Sanctum::actingAs($hr);
        $office = $this->postJson('/api/attendance/offices', [
            'name' => 'Office',
            'address' => 'Main Street',
            'latitude' => 37.7749,
            'longitude' => -122.4194,
            'geofenceRadiusMeters' => 200,
            'maxAccuracyMeters' => 100,
        ])->assertOk()->json();
        $this->putJson('/api/attendance/offices/'.$office['id'], [
            'name' => 'Office',
            'address' => 'Main Street',
            'latitude' => 37.7749,
            'longitude' => -122.4194,
            'geofenceRadiusMeters' => 200,
            'maxAccuracyMeters' => 100,
            'isActive' => true,
        ])->assertOk()->assertJsonPath('name', 'Office');

        Carbon::setTestNow('2026-12-28 09:00:00 UTC');
        Sanctum::actingAs($user);
        $this->postJson('/api/attendance/check-in', [
            'method' => 'GPS',
            'officeLocationId' => $office['id'],
            'latitude' => 37.7749,
            'longitude' => -122.4194,
            'accuracyMeters' => 10,
            'notes' => '  start  ',
        ])->assertOk()
            ->assertJsonPath('method', 'GPS')
            ->assertJsonPath('checkInLocation.verificationStatus', 'Verified')
            ->assertJsonPath('checkInLocation.latitude', 37.7749)
            ->assertJsonPath('notes', 'start');

        Carbon::setTestNow('2026-12-28 12:00:00 UTC');
        $this->postJson('/api/attendance/breaks/start', ['label' => '  Lunch  '])
            ->assertOk()->assertJsonPath('breaks.0.label', 'Lunch');

        Carbon::setTestNow('2026-12-28 12:30:00 UTC');
        $this->postJson('/api/attendance/breaks/end')->assertOk()
            ->assertJsonPath('totalBreakMinutes', 30);

        Carbon::setTestNow('2026-12-28 18:00:00 UTC');
        $this->postJson('/api/attendance/check-out', ['method' => 'Web'])
            ->assertOk()
            ->assertJsonPath('workedMinutes', 510)
            ->assertJsonPath('overtimeMinutes', 30)
            ->assertJsonPath('totalBreakMinutes', 30);

        AttendanceRecord::query()->create([
            'employee_id' => $other->id,
            'date' => '2026-12-27',
            'check_in_time' => '09:00',
            'check_in_location' => ['latitude' => 1.2, 'longitude' => 3.4, 'verificationStatus' => 'Verified'],
        ]);
        $this->getJson('/api/attendance?startDate=2026-12-27&endDate=2026-12-28&page=1&pageSize=1')
            ->assertOk()
            ->assertJsonCount(1)
            ->assertJsonPath('0.employeeId', $employee->id)
            ->assertJsonPath('0.checkInLocation.latitude', 37.7749);

        $manager = $this->user('Manager');
        $manager->forceFill(['employee_id' => $employee->id, 'department_id' => $department->id])->save();
        Sanctum::actingAs($manager);
        $this->getJson('/api/attendance')->assertOk()
            ->assertJsonCount(2)
            ->assertJsonPath('0.checkInLocation.latitude', 37.7749)
            ->assertJsonPath('1.checkInLocation.latitude', null);
    }

    public function test_manual_filter_export_correction_review_and_scoping(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $department = $this->department();
        $employee = $this->employee($department, 'staff@example.com');
        $otherDepartment = Department::query()->create(['name' => 'Sales', 'code' => 'SALES']);
        $other = $this->employee($otherDepartment, 'sales@example.com');
        $hr = $this->user('HR');
        Sanctum::actingAs($hr);

        $this->postJson('/api/attendance', [
            'employeeId' => $employee->id,
            'date' => '2026-12-20',
            'checkInTime' => '09:00',
            'checkOutTime' => '17:30',
            'status' => 'Present',
            'notes' => 'manual, entry',
        ])->assertOk()->assertJsonPath('departmentName', 'Engineering');
        $this->postJson('/api/attendance', [
            'employeeId' => $other->id,
            'date' => '2026-12-19',
            'checkInTime' => '10:00',
            'status' => 'Late',
        ])->assertOk();

        $this->getJson('/api/attendance?departmentId='.$department->id.'&status=Present&page=1&pageSize=10')
            ->assertOk()->assertJsonCount(1)->assertJsonPath('0.employeeCode', $employee->employee_code);
        $this->getJson('/api/attendance?startDate=2026-12-25&endDate=2026-12-20')
            ->assertBadRequest()->assertJsonPath('message', 'Start date cannot be later than end date.');
        $this->get('/api/attendance/export?startDate=2026-12-20&endDate=2026-12-20')
            ->assertOk()
            ->assertHeader('content-type', 'text/csv; charset=utf-8')
            ->assertSee('"manual, entry"', false);

        $staffUser = $this->user('Employee', $employee);
        Sanctum::actingAs($staffUser);
        $this->getJson('/api/attendance?employeeId='.$other->id)->assertForbidden();
        $correction = $this->postJson('/api/attendance/corrections', [
            'date' => '2026-12-21',
            'requestedCheckInTime' => '08:45',
            'requestedCheckOutTime' => '17:15',
            'requestedStatus' => 'Present',
            'reason' => 'Forgot to check in',
        ])->assertOk()->assertJsonPath('status', 'Pending')->json();
        $this->getJson('/api/attendance/corrections')->assertOk()->assertJsonCount(1);

        Sanctum::actingAs($hr);
        $this->patchJson('/api/attendance/corrections/'.$correction['id'].'/review', [
            'status' => 'Approved',
            'reviewerComment' => '  Verified  ',
        ])->assertOk()
            ->assertJsonPath('status', 'Approved')
            ->assertJsonPath('reviewerComment', 'Verified');
        $this->assertDatabaseHas('attendance_records', [
            'employee_id' => $employee->id,
            'date' => '2026-12-21',
            'check_in_time' => '08:45',
            'status' => 'Present',
        ]);
    }

    public function test_shifts_are_unique_and_self_attendance_toggles_once_per_day(): void
    {
        $this->seed(HrDefaultsSeeder::class);
        $department = $this->department();
        $employee = $this->employee($department, 'self@example.com');
        $user = $this->user('Employee', $employee);
        Sanctum::actingAs($user);

        Carbon::setTestNow('2026-12-28 09:00:00 UTC');
        $this->postJson('/api/attendance/self')->assertOk()->assertJsonPath('action', 'CheckedIn');
        Carbon::setTestNow('2026-12-28 17:00:00 UTC');
        $this->postJson('/api/attendance/self')->assertOk()->assertJsonPath('action', 'CheckedOut');
        $this->postJson('/api/attendance/self')->assertOk()->assertJsonPath('action', 'AlreadyCompleted');

        Sanctum::actingAs($this->user('HR'));
        $shift = [
            'name' => 'Day Shift',
            'code' => 'DAY-01',
            'startTime' => '09:00',
            'endTime' => '17:00',
            'gracePeriodMinutes' => 15,
            'halfDayHoursThreshold' => 4,
            'fullDayHours' => 8,
            'isActive' => true,
        ];
        $shiftId = $this->postJson('/api/attendance/shifts', $shift)
            ->assertOk()->assertJsonPath('code', 'DAY-01')->json('id');
        $this->postJson('/api/attendance/shifts', $shift)->assertConflict();
        $this->putJson('/api/attendance/shifts/'.$shiftId, [
            ...$shift,
            'name' => 'Day Shift Updated',
        ])->assertOk()->assertJsonPath('name', 'Day Shift Updated');
        $this->deleteJson('/api/attendance/shifts/'.$shiftId)->assertNoContent();

        $office = $this->postJson('/api/attendance/offices', [
            'name' => 'Branch Office',
            'latitude' => 34,
            'longitude' => -118,
        ])->assertOk()->json();
        $this->deleteJson('/api/attendance/offices/'.$office['id'])->assertNoContent();
    }

    private function department(): Department
    {
        return Department::query()->create(['name' => 'Engineering', 'code' => 'ENG']);
    }

    private function employee(Department $department, string $email): Employee
    {
        return Employee::query()->create([
            'employee_code' => strtoupper(substr(md5($email), 0, 8)),
            'first_name' => 'Test',
            'last_name' => 'Worker',
            'email' => $email,
            'job_title' => 'Engineer',
            'department_id' => $department->id,
            'hire_date' => '2024-01-15',
            'status' => 'Active',
        ]);
    }

    private function user(string $role, ?Employee $employee = null): User
    {
        return User::query()->create([
            'full_name' => "{$role} User",
            'email' => $employee?->email ?? strtolower($role).'@example.com',
            'password' => 'StrongPassword123!',
            'role' => $role,
            'is_verified' => true,
            'is_active' => true,
            'employee_id' => $employee?->id,
            'department_id' => $employee?->department_id,
        ]);
    }
}
