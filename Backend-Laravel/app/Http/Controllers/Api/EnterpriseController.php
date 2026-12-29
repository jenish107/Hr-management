<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AssetAssignment;
use App\Models\ApprovalInstance;
use App\Models\ApprovalWorkflow;
use App\Models\AuditLog;
use App\Models\CandidateRecord;
use App\Models\CompanyAsset;
use App\Models\Employee;
use App\Models\EmployeeGoal;
use App\Models\ExpenseClaim;
use App\Models\InterviewSchedule;
use App\Models\JobOpening;
use App\Models\NotificationRecord;
use App\Models\PerformanceReview;
use App\Models\Role;
use App\Models\TrainingEnrollment;
use App\Models\TrainingProgram;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;

class EnterpriseController extends Controller
{
    private const CANDIDATE_STAGES = ['Applied', 'Screening', 'Shortlisted', 'Interview', 'Selected', 'Offer', 'Hired', 'Rejected'];
    private const EXPENSE_STATUSES = ['Pending', 'Approved', 'Rejected', 'Reimbursed'];
    private const ASSET_STATUSES = ['Available', 'Assigned', 'UnderMaintenance', 'Damaged', 'Retired'];

    public function performanceOverview(Request $request): JsonResponse
    {
        $scope = $this->scopeEmployeeIds($request->user());

        return response()->json([
            'goals' => $this->goalsQuery($scope)->get()->map(fn (EmployeeGoal $goal): array => $this->goalToApi($goal)),
            'reviews' => $this->reviewsQuery($scope)->get()->map(fn (PerformanceReview $review): array => $this->reviewToApi($review)),
        ]);
    }

    public function goals(Request $request): JsonResponse
    {
        return response()->json($this->goalsQuery($this->scopeEmployeeIds($request->user()))->get()
            ->map(fn (EmployeeGoal $goal): array => $this->goalToApi($goal)));
    }

    public function createGoal(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['sometimes', 'integer'],
            'title' => ['required', 'string', 'max:120'],
            'description' => ['sometimes', 'nullable', 'string', 'max:300'],
            'period' => ['sometimes', 'string', 'max:40'],
            'progressPercent' => ['sometimes', 'integer', 'between:0,100'],
            'status' => ['sometimes', 'string', 'max:40'],
        ]);
        $user = $request->user();
        $scope = $this->scopeEmployeeIds($user);
        $employeeId = (int) ($validated['employeeId'] ?? 0);
        if ($scope !== null) {
            $employeeId = $employeeId > 0 ? $employeeId : (int) ($this->resolveEmployeeId($user) ?? 0);
            if ($employeeId <= 0 || ! in_array($employeeId, $scope, true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }
        }
        if (! Employee::query()->whereKey($employeeId)->exists()) {
            return response()->json(['message' => 'Employee not found.'], 400);
        }
        $goal = EmployeeGoal::query()->create([
            'employee_id' => $employeeId,
            'title' => trim($validated['title']),
            'description' => trim($validated['description'] ?? ''),
            'period' => $validated['period'] ?? 'Q1 2026',
            'progress_percent' => $validated['progressPercent'] ?? 0,
            'status' => $validated['status'] ?? 'InProgress',
            'created_at_utc' => now()->utc(),
        ]);

        return response()->json($this->goalToApi($goal));
    }

    public function updateGoalProgress(Request $request, int $id): JsonResponse
    {
        $request->merge([
            'percent' => $request->query('percent'),
            'status' => $request->query('status', 'InProgress'),
        ]);
        $validated = $request->validate([
            'percent' => ['required', 'integer'],
            'status' => ['sometimes', 'string', 'max:40'],
        ]);
        $goal = EmployeeGoal::query()->find($id);
        if ($goal === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $scope = $this->scopeEmployeeIds($request->user());
        if ($scope !== null && ! in_array((int) $goal->employee_id, $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $goal->update([
            'progress_percent' => max(0, min(100, (int) $validated['percent'])),
            'status' => $validated['status'] ?? 'InProgress',
        ]);

        return response()->json($this->goalToApi($goal->refresh()));
    }

    public function reviews(Request $request): JsonResponse
    {
        return response()->json($this->reviewsQuery($this->scopeEmployeeIds($request->user()))->get()
            ->map(fn (PerformanceReview $review): array => $this->reviewToApi($review)));
    }

    public function createReview(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['required', 'integer', 'exists:employees,id'],
            'employeeName' => ['sometimes', 'string', 'max:120'],
            'cycle' => ['sometimes', 'string', 'max:40'],
            'selfAssessment' => ['sometimes', 'string'],
            'managerFeedback' => ['sometimes', 'string'],
            'teamLeaderFeedback' => ['sometimes', 'string'],
            'rating' => ['sometimes', 'numeric', 'between:1,5'],
            'status' => ['sometimes', 'string', 'max:40'],
        ]);
        $review = PerformanceReview::query()->create([
            'employee_id' => $validated['employeeId'],
            'employee_name' => $validated['employeeName'] ?? '',
            'cycle' => $validated['cycle'] ?? 'Q1 2026',
            'self_assessment' => $validated['selfAssessment'] ?? '',
            'manager_feedback' => $validated['managerFeedback'] ?? '',
            'team_leader_feedback' => $validated['teamLeaderFeedback'] ?? '',
            'rating' => $validated['rating'] ?? 3,
            'status' => $validated['status'] ?? 'Draft',
            'reviewed_by_user_id' => $request->user()->id,
            'created_at_utc' => now()->utc(),
        ]);

        return response()->json($this->reviewToApi($review));
    }

    public function recruitmentOverview(Request $request): JsonResponse
    {
        $validated = $request->validate(['jobId' => ['sometimes', 'nullable', 'integer', 'exists:job_openings,id']]);

        return response()->json([
            'jobs' => JobOpening::query()->orderByDesc('id')->get()->map(fn (JobOpening $job): array => $this->jobToApi($job)),
            'candidates' => $this->candidatesQuery($validated['jobId'] ?? null)->get()
                ->map(fn (CandidateRecord $candidate): array => $this->candidateToApi($candidate)),
        ]);
    }

    public function jobs(): JsonResponse
    {
        return response()->json(JobOpening::query()->orderByDesc('id')->get()
            ->map(fn (JobOpening $job): array => $this->jobToApi($job)));
    }

    public function createJob(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'title' => ['required', 'string', 'max:120'],
            'departmentName' => ['sometimes', 'string', 'max:120'],
            'departmentId' => ['sometimes', 'nullable', 'integer', 'exists:departments,id'],
            'location' => ['sometimes', 'string', 'max:120'],
            'employmentType' => ['sometimes', 'string', 'max:40'],
            'openPositions' => ['sometimes', 'integer', 'min:1', 'max:1000'],
            'description' => ['sometimes', 'string'],
            'status' => ['sometimes', 'string', 'max:40'],
        ]);
        $job = JobOpening::query()->create([
            'title' => trim($validated['title']),
            'department_name' => $validated['departmentName'] ?? '',
            'department_id' => $validated['departmentId'] ?? null,
            'location' => $validated['location'] ?? 'Remote',
            'employment_type' => $validated['employmentType'] ?? 'FullTime',
            'open_positions' => $validated['openPositions'] ?? 1,
            'description' => $validated['description'] ?? '',
            'status' => $validated['status'] ?? 'Open',
            'created_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'recruitment.job_created', 'Recruitment', 'JobOpening', $job->id);

        return response()->json($this->jobToApi($job));
    }

    public function candidates(Request $request): JsonResponse
    {
        $validated = $request->validate(['jobId' => ['sometimes', 'nullable', 'integer', 'exists:job_openings,id']]);

        return response()->json($this->candidatesQuery($validated['jobId'] ?? null)->get()
            ->map(fn (CandidateRecord $candidate): array => $this->candidateToApi($candidate)));
    }

    public function createCandidate(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'jobOpeningId' => ['required', 'integer', 'exists:job_openings,id'],
            'fullName' => ['required', 'string', 'max:100'],
            'email' => ['required', 'email', 'max:120'],
            'phone' => ['sometimes', 'string', 'max:40'],
            'resumeUrl' => ['sometimes', 'string', 'max:500'],
            'stage' => ['sometimes', 'string', 'in:'.implode(',', self::CANDIDATE_STAGES)],
            'notes' => ['sometimes', 'string'],
        ]);
        $candidate = CandidateRecord::query()->create([
            'job_opening_id' => $validated['jobOpeningId'],
            'full_name' => trim($validated['fullName']),
            'email' => trim($validated['email']),
            'phone' => $validated['phone'] ?? '',
            'resume_url' => $validated['resumeUrl'] ?? '',
            'stage' => $validated['stage'] ?? 'Applied',
            'notes' => $validated['notes'] ?? '',
            'created_at_utc' => now()->utc(),
        ]);

        return response()->json($this->candidateToApi($candidate));
    }

    public function updateCandidateStage(Request $request, int $id): JsonResponse
    {
        $request->merge(['stage' => $request->query('stage')]);
        $validated = $request->validate(['stage' => ['required', 'string', 'in:'.implode(',', self::CANDIDATE_STAGES)]]);
        $candidate = CandidateRecord::query()->find($id);
        if ($candidate === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $candidate->update(['stage' => $validated['stage']]);
        $this->audit($request, 'recruitment.stage_updated', 'Recruitment', 'Candidate', $id, ['stage' => $validated['stage']]);

        return response()->json($this->candidateToApi($candidate->refresh()));
    }

    public function interviews(): JsonResponse
    {
        return response()->json(InterviewSchedule::query()->orderByDesc('scheduled_at_utc')->get()
            ->map(fn (InterviewSchedule $interview): array => $this->interviewToApi($interview)));
    }

    public function scheduleInterview(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'candidateId' => ['required', 'integer', 'exists:candidate_records,id'],
            'interviewerName' => ['sometimes', 'string', 'max:120'],
            'scheduledAtUtc' => ['required', 'date'],
            'mode' => ['sometimes', 'string', 'max:40'],
            'feedback' => ['sometimes', 'string'],
            'status' => ['sometimes', 'string', 'max:40'],
        ]);
        $interview = InterviewSchedule::query()->create([
            'candidate_id' => $validated['candidateId'],
            'interviewer_name' => $validated['interviewerName'] ?? '',
            'scheduled_at_utc' => Carbon::parse($validated['scheduledAtUtc'])->utc(),
            'mode' => $validated['mode'] ?? 'Video',
            'feedback' => $validated['feedback'] ?? '',
            'status' => $validated['status'] ?? 'Scheduled',
        ]);

        return response()->json($this->interviewToApi($interview));
    }

    public function trainingPrograms(): JsonResponse
    {
        return response()->json(TrainingProgram::query()->orderByDesc('id')->get()
            ->map(fn (TrainingProgram $program): array => $this->trainingProgramToApi($program)));
    }

    public function createTrainingProgram(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'title' => ['required', 'string', 'max:120'],
            'category' => ['sometimes', 'string', 'max:80'],
            'trainerName' => ['sometimes', 'string', 'max:120'],
            'durationHours' => ['sometimes', 'integer', 'min:1', 'max:1000'],
            'startDate' => ['required', 'date'],
            'status' => ['sometimes', 'string', 'max:40'],
            'description' => ['sometimes', 'string'],
        ]);
        $program = TrainingProgram::query()->create([
            'title' => trim($validated['title']),
            'category' => $validated['category'] ?? 'Technical',
            'trainer_name' => $validated['trainerName'] ?? '',
            'duration_hours' => $validated['durationHours'] ?? 8,
            'start_date' => $validated['startDate'],
            'status' => $validated['status'] ?? 'Active',
            'description' => $validated['description'] ?? '',
        ]);

        return response()->json($this->trainingProgramToApi($program));
    }

    public function enrollments(Request $request): JsonResponse
    {
        $user = $request->user();
        $canManage = $user->role === 'SuperAdmin' || $this->hasPermission($user, 'training.manage');
        $scope = $canManage ? null : $this->scopeEmployeeIds($user);
        $query = TrainingEnrollment::query()->orderByDesc('id');
        if ($scope !== null) {
            $query->whereIn('employee_id', $scope);
        }

        return response()->json($query->get()->map(fn (TrainingEnrollment $enrollment): array => $this->enrollmentToApi($enrollment)));
    }

    public function enroll(Request $request, int $programId): JsonResponse
    {
        $request->merge([
            'employeeId' => $request->query('employeeId'),
            'employeeName' => $request->query('employeeName'),
        ]);
        $validated = $request->validate([
            'employeeId' => ['required', 'integer', 'exists:employees,id'],
            'employeeName' => ['required', 'string', 'max:120'],
        ]);
        if (! TrainingProgram::query()->whereKey($programId)->exists()) {
            return response()->json(['message' => 'Training program not found.'], 404);
        }
        $user = $request->user();
        $canManage = $user->role === 'SuperAdmin' || $this->hasPermission($user, 'training.manage');
        $scope = $canManage ? null : $this->scopeEmployeeIds($user);
        if ($scope !== null && ! in_array((int) $validated['employeeId'], $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        if (TrainingEnrollment::query()->where('program_id', $programId)->where('employee_id', $validated['employeeId'])->exists()) {
            return response()->json(['message' => 'Employee is already enrolled in this program.'], 409);
        }
        $enrollment = TrainingEnrollment::query()->create([
            'program_id' => $programId,
            'employee_id' => $validated['employeeId'],
            'employee_name' => trim($validated['employeeName']),
            'status' => 'Enrolled',
            'completion_percent' => 0,
            'feedback' => '',
            'enrolled_at_utc' => now()->utc(),
        ]);
        $this->notifyEmployee((int) $enrollment->employee_id, 'Training Enrollment', 'You have been enrolled in a new training program.', 'Training', $programId, '/training');

        return response()->json($this->enrollmentToApi($enrollment));
    }

    public function updateEnrollmentProgress(Request $request, int $id): JsonResponse
    {
        $request->merge([
            'percent' => $request->query('percent'),
            'feedback' => $request->query('feedback'),
        ]);
        $validated = $request->validate([
            'percent' => ['required', 'integer'],
            'feedback' => ['sometimes', 'nullable', 'string', 'max:2000'],
        ]);
        $enrollment = TrainingEnrollment::query()->find($id);
        if ($enrollment === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $user = $request->user();
        $canManage = $user->role === 'SuperAdmin' || $this->hasPermission($user, 'training.manage');
        $scope = $canManage ? null : $this->scopeEmployeeIds($user);
        if ($scope !== null && ! in_array((int) $enrollment->employee_id, $scope, true)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $percent = max(0, min(100, (int) $validated['percent']));
        $enrollment->update([
            'completion_percent' => $percent,
            'status' => $percent >= 100 ? 'Completed' : 'InProgress',
            'feedback' => $validated['feedback'] ?? '',
            'completed_at_utc' => $percent >= 100 ? now()->utc() : null,
        ]);

        return response()->json($this->enrollmentToApi($enrollment->refresh()));
    }

    public function assets(Request $request): JsonResponse
    {
        $user = $request->user();
        $canManage = $user->role === 'SuperAdmin' || $this->hasPermission($user, 'asset.manage');
        $scope = $canManage ? null : $this->scopeEmployeeIds($user);
        $query = CompanyAsset::query()->orderByDesc('id');
        if ($scope !== null) {
            $query->whereIn('assigned_to_employee_id', $scope);
        }

        return response()->json($query->get()->map(fn (CompanyAsset $asset): array => $this->assetToApi($asset)));
    }

    public function createAsset(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'name' => ['required', 'string', 'max:100'],
            'category' => ['sometimes', 'string', 'max:80'],
            'serialNumber' => ['required', 'string', 'max:60'],
            'purchaseDate' => ['required', 'date'],
            'purchasePrice' => ['sometimes', 'numeric', 'min:0'],
            'warrantyUntil' => ['sometimes', 'nullable', 'date'],
            'status' => ['sometimes', 'string', 'in:'.implode(',', self::ASSET_STATUSES)],
        ]);
        $serial = strtoupper(trim($validated['serialNumber']));
        if (CompanyAsset::query()->where('serial_number', $serial)->exists()) {
            return response()->json(['message' => "Asset serial '{$serial}' already exists."], 409);
        }
        $asset = CompanyAsset::query()->create([
            'name' => trim($validated['name']),
            'category' => $validated['category'] ?? 'Laptop',
            'serial_number' => $serial,
            'purchase_date' => $validated['purchaseDate'],
            'purchase_price' => $validated['purchasePrice'] ?? 0,
            'warranty_until' => $validated['warrantyUntil'] ?? null,
            'status' => $validated['status'] ?? 'Available',
        ]);
        $this->audit($request, 'asset.created', 'Assets', 'Asset', $asset->id);

        return response()->json($this->assetToApi($asset));
    }

    public function assignAsset(Request $request, int $id): JsonResponse
    {
        $request->merge([
            'employeeId' => $request->query('employeeId'),
            'employeeName' => $request->query('employeeName'),
            'notes' => $request->query('notes', ''),
        ]);
        $validated = $request->validate([
            'employeeId' => ['required', 'integer', 'exists:employees,id'],
            'employeeName' => ['required', 'string', 'max:120'],
            'notes' => ['sometimes', 'string', 'max:500'],
        ]);
        $result = DB::transaction(function () use ($id, $validated): array {
            $asset = CompanyAsset::query()->lockForUpdate()->find($id);
            if ($asset === null) {
                return ['status' => 404, 'message' => 'Asset not found.'];
            }
            if ($asset->status !== 'Available') {
                return ['status' => 409, 'message' => 'Asset is not available for assignment.'];
            }
            $asset->update([
                'status' => 'Assigned',
                'assigned_to_employee_id' => $validated['employeeId'],
                'assigned_to_name' => trim($validated['employeeName']),
            ]);
            AssetAssignment::query()->create([
                'asset_id' => $asset->id,
                'employee_id' => $validated['employeeId'],
                'employee_name' => trim($validated['employeeName']),
                'assigned_at_utc' => now()->utc(),
                'notes' => $validated['notes'] ?? '',
            ]);

            return ['asset' => $asset->fresh()];
        });
        if (isset($result['status'])) {
            return response()->json(['message' => $result['message']], $result['status']);
        }
        $asset = $result['asset'];
        $this->audit($request, 'asset.assigned', 'Assets', 'Asset', $asset->id, [
            'employeeId' => $validated['employeeId'], 'employeeName' => $validated['employeeName'],
        ]);
        $this->notifyEmployee(
            (int) $validated['employeeId'],
            'Asset Assigned',
            "Company asset {$asset->name} has been assigned to you.",
            'Assets',
            $asset->id,
            '/assets',
        );

        return response()->json($this->assetToApi($asset));
    }

    public function returnAsset(Request $request, int $id): JsonResponse
    {
        $result = DB::transaction(function () use ($id): array {
            $asset = CompanyAsset::query()->lockForUpdate()->find($id);
            if ($asset === null) {
                return ['status' => 404, 'message' => 'Asset not found.'];
            }
            if ($asset->status !== 'Assigned') {
                return ['status' => 409, 'message' => 'Asset is not currently assigned.'];
            }
            $asset->update([
                'status' => 'Available',
                'assigned_to_employee_id' => null,
                'assigned_to_name' => null,
            ]);
            AssetAssignment::query()->where('asset_id', $asset->id)->whereNull('returned_at_utc')
                ->orderByDesc('id')->limit(1)->update(['returned_at_utc' => now()->utc()]);

            return ['asset' => $asset->fresh()];
        });
        if (isset($result['status'])) {
            return response()->json(['message' => $result['message']], $result['status']);
        }
        $asset = $result['asset'];
        $this->audit($request, 'asset.returned', 'Assets', 'Asset', $asset->id);

        return response()->json($this->assetToApi($asset));
    }

    public function expenses(Request $request): JsonResponse
    {
        $scope = $this->scopeEmployeeIds($request->user());
        $query = ExpenseClaim::query()->orderByDesc('created_at_utc');
        if ($scope !== null) {
            $query->whereIn('employee_id', $scope);
        }

        return response()->json($query->get()->map(fn (ExpenseClaim $claim): array => $this->expenseToApi($claim)));
    }

    public function submitExpense(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['sometimes', 'integer'],
            'employeeName' => ['sometimes', 'string', 'max:120'],
            'category' => ['sometimes', 'string', 'max:80'],
            'amount' => ['required', 'numeric', 'gt:0'],
            'currency' => ['sometimes', 'string', 'max:8'],
            'description' => ['required', 'string', 'max:300'],
            'receiptUrl' => ['sometimes', 'nullable', 'string', 'max:500'],
        ]);
        $user = $request->user();
        $scope = $this->scopeEmployeeIds($user);
        $employeeId = (int) ($validated['employeeId'] ?? 0);
        if ($scope !== null) {
            $employeeId = $employeeId > 0 ? $employeeId : (int) ($this->resolveEmployeeId($user) ?? 0);
            if ($employeeId <= 0 || ! in_array($employeeId, $scope, true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }
        }
        $employee = Employee::query()->find($employeeId);
        if ($employee === null) {
            return response()->json(['message' => 'Employee not found.'], 400);
        }
        $claim = DB::transaction(function () use ($validated, $employee, $employeeId, $user): ExpenseClaim {
            $claim = ExpenseClaim::query()->create([
                'employee_id' => $employeeId,
                'employee_name' => $validated['employeeName'] ?? trim($employee->first_name.' '.$employee->last_name),
                'category' => $validated['category'] ?? 'Travel',
                'amount' => $validated['amount'],
                'currency' => strtoupper($validated['currency'] ?? 'USD'),
                'description' => trim($validated['description']),
                'receipt_url' => $validated['receiptUrl'] ?? null,
                'status' => 'Pending',
                'created_at_utc' => now()->utc(),
            ]);
            $claim->update(['approval_instance_id' => $this->startApprovalInstance('Expense', 'ExpenseClaim', $claim->id, $employeeId, $user->id)]);

            return $claim->fresh();
        });
        $this->audit($request, 'expense.submitted', 'Expenses', 'ExpenseClaim', $claim->id, [
            'amount' => $claim->amount, 'currency' => $claim->currency,
        ]);

        return response()->json($this->expenseToApi($claim));
    }

    public function reviewExpense(Request $request, int $id): JsonResponse
    {
        $request->merge([
            'status' => $request->query('status'),
            'comment' => $request->query('comment'),
        ]);
        $validated = $request->validate([
            'status' => ['required', 'string', 'in:'.implode(',', self::EXPENSE_STATUSES)],
            'comment' => ['sometimes', 'nullable', 'string', 'max:500'],
        ]);
        $result = DB::transaction(function () use ($id, $validated, $request): array {
            $claim = ExpenseClaim::query()->lockForUpdate()->find($id);
            if ($claim === null) {
                return ['status' => 404];
            }
            if ($claim->status !== 'Pending') {
                return ['status' => 409, 'message' => "Expense claim is already {$claim->status}."];
            }
            $claim->update([
                'status' => $validated['status'],
                'reviewed_by_user_id' => $request->user()->id,
                'reviewer_comment' => isset($validated['comment']) ? trim($validated['comment']) : null,
                'reimbursed_at_utc' => $validated['status'] === 'Reimbursed' ? now()->utc() : null,
            ]);

            return ['claim' => $claim->fresh()];
        });
        if (isset($result['status'])) {
            if ($result['status'] === 404) {
                return response()->json(['message' => 'Not Found'], 404);
            }

            return response()->json(['message' => $result['message']], 409);
        }
        $claim = $result['claim'];
        $this->audit($request, 'expense.'.strtolower($claim->status), 'Expenses', 'ExpenseClaim', $claim->id, [
            'status' => $claim->status, 'comment' => $validated['comment'] ?? null,
        ]);
        $this->notifyEmployee(
            (int) $claim->employee_id,
            'Expense Claim Updated',
            "Your expense claim status is now {$claim->status}.",
            'Expenses',
            $claim->id,
            '/expenses',
        );

        return response()->json($this->expenseToApi($claim));
    }

    private function goalsQuery(?array $scope): Builder
    {
        return EmployeeGoal::query()
            ->when($scope !== null, fn (Builder $query) => $query->whereIn('employee_id', $scope))
            ->orderByDesc('id');
    }

    private function reviewsQuery(?array $scope): Builder
    {
        return PerformanceReview::query()
            ->when($scope !== null, fn (Builder $query) => $query->whereIn('employee_id', $scope))
            ->orderByDesc('id');
    }

    private function candidatesQuery(?int $jobId): Builder
    {
        return CandidateRecord::query()
            ->when($jobId !== null, fn (Builder $query) => $query->where('job_opening_id', $jobId))
            ->orderByDesc('id');
    }

    private function scopeEmployeeIds(User $user): ?array
    {
        if ($user->role === 'SuperAdmin' || $this->hasPermission($user, 'employee.view_all')) {
            return null;
        }
        $employeeId = $this->resolveEmployeeId($user);
        if ($employeeId === null) {
            return [];
        }

        return Employee::query()
            ->where('id', $employeeId)
            ->orWhere('manager_id', $employeeId)
            ->orWhere('team_leader_id', $employeeId)
            ->pluck('id')
            ->map(fn ($id): int => (int) $id)
            ->all();
    }

    private function resolveEmployeeId(User $user): ?int
    {
        if ($user->employee_id !== null) {
            return (int) $user->employee_id;
        }
        $id = Employee::query()->where('email', $user->email)->value('id');

        return $id === null ? null : (int) $id;
    }

    private function hasPermission(User $user, string $permission): bool
    {
        return Role::query()->with('permissions')->where('code', $user->role)->first()?->permissions
            ->contains('key', $permission) ?? false;
    }

    private function startApprovalInstance(
        string $module,
        string $entityType,
        int $entityId,
        ?int $requesterEmployeeId,
        ?int $requesterUserId,
    ): ?int {
        $workflow = ApprovalWorkflow::query()->with('steps')->where('module', $module)
            ->where('is_active', true)->orderByDesc('department_id')->first();
        if ($workflow === null || $workflow->steps->isEmpty()) {
            return null;
        }
        $snapshots = $workflow->steps->map(fn ($step): array => [
            'stepOrder' => $step->step_order,
            'name' => $step->name,
            'approverType' => $step->approver_type,
            'approverRole' => $step->approver_role,
            'approverUserId' => $step->approver_user_id,
            'isParallel' => $step->is_parallel,
            'isRequired' => $step->is_required,
            'stepStatus' => 'Pending',
            'approvedByUserIds' => [],
            'completedAtUtc' => null,
        ])->all();

        return ApprovalInstance::query()->create([
            'workflow_id' => $workflow->id,
            'workflow_name_snapshot' => $workflow->name,
            'module' => $module,
            'entity_type' => $entityType,
            'entity_id' => $entityId,
            'requester_employee_id' => $requesterEmployeeId,
            'requester_user_id' => $requesterUserId,
            'current_step_order' => min(array_column($snapshots, 'stepOrder')),
            'status' => 'Pending',
            'step_snapshots' => $snapshots,
        ])->id;
    }

    private function goalToApi(EmployeeGoal $goal): array
    {
        return [
            'id' => $goal->id, 'employeeId' => $goal->employee_id, 'title' => $goal->title,
            'description' => $goal->description, 'period' => $goal->period,
            'progressPercent' => $goal->progress_percent, 'status' => $goal->status,
            'createdAtUtc' => $goal->created_at_utc?->toISOString(),
        ];
    }

    private function reviewToApi(PerformanceReview $review): array
    {
        return [
            'id' => $review->id, 'employeeId' => $review->employee_id, 'employeeName' => $review->employee_name,
            'cycle' => $review->cycle, 'selfAssessment' => $review->self_assessment,
            'managerFeedback' => $review->manager_feedback, 'teamLeaderFeedback' => $review->team_leader_feedback,
            'rating' => (float) $review->rating, 'status' => $review->status,
            'reviewedByUserId' => $review->reviewed_by_user_id, 'createdAtUtc' => $review->created_at_utc?->toISOString(),
        ];
    }

    private function jobToApi(JobOpening $job): array
    {
        return [
            'id' => $job->id, 'title' => $job->title, 'departmentName' => $job->department_name,
            'departmentId' => $job->department_id, 'location' => $job->location,
            'employmentType' => $job->employment_type, 'openPositions' => $job->open_positions,
            'description' => $job->description, 'status' => $job->status,
            'createdAtUtc' => $job->created_at_utc?->toISOString(),
        ];
    }

    private function candidateToApi(CandidateRecord $candidate): array
    {
        return [
            'id' => $candidate->id, 'jobOpeningId' => $candidate->job_opening_id,
            'fullName' => $candidate->full_name, 'email' => $candidate->email, 'phone' => $candidate->phone,
            'resumeUrl' => $candidate->resume_url, 'stage' => $candidate->stage, 'notes' => $candidate->notes,
            'createdAtUtc' => $candidate->created_at_utc?->toISOString(),
        ];
    }

    private function interviewToApi(InterviewSchedule $interview): array
    {
        return [
            'id' => $interview->id, 'candidateId' => $interview->candidate_id,
            'interviewerName' => $interview->interviewer_name,
            'scheduledAtUtc' => $interview->scheduled_at_utc?->toISOString(),
            'mode' => $interview->mode, 'feedback' => $interview->feedback, 'status' => $interview->status,
        ];
    }

    private function trainingProgramToApi(TrainingProgram $program): array
    {
        return [
            'id' => $program->id, 'title' => $program->title, 'category' => $program->category,
            'trainerName' => $program->trainer_name, 'durationHours' => $program->duration_hours,
            'startDate' => $program->start_date->toDateString(), 'status' => $program->status,
            'description' => $program->description,
        ];
    }

    private function enrollmentToApi(TrainingEnrollment $enrollment): array
    {
        return [
            'id' => $enrollment->id, 'programId' => $enrollment->program_id,
            'employeeId' => $enrollment->employee_id, 'employeeName' => $enrollment->employee_name,
            'status' => $enrollment->status, 'completionPercent' => $enrollment->completion_percent,
            'feedback' => $enrollment->feedback, 'certificateUrl' => $enrollment->certificate_url,
            'enrolledAtUtc' => $enrollment->enrolled_at_utc?->toISOString(),
            'completedAtUtc' => $enrollment->completed_at_utc?->toISOString(),
        ];
    }

    private function assetToApi(CompanyAsset $asset): array
    {
        return [
            'id' => $asset->id, 'name' => $asset->name, 'category' => $asset->category,
            'serialNumber' => $asset->serial_number, 'purchaseDate' => $asset->purchase_date->toDateString(),
            'purchasePrice' => (float) $asset->purchase_price,
            'warrantyUntil' => $asset->warranty_until?->toDateString(), 'status' => $asset->status,
            'assignedToEmployeeId' => $asset->assigned_to_employee_id, 'assignedToName' => $asset->assigned_to_name,
        ];
    }

    private function expenseToApi(ExpenseClaim $claim): array
    {
        return [
            'id' => $claim->id, 'employeeId' => $claim->employee_id, 'employeeName' => $claim->employee_name,
            'category' => $claim->category, 'amount' => (float) $claim->amount, 'currency' => $claim->currency,
            'description' => $claim->description, 'receiptUrl' => $claim->receipt_url, 'status' => $claim->status,
            'approvalInstanceId' => $claim->approval_instance_id, 'reviewedByUserId' => $claim->reviewed_by_user_id,
            'reviewerComment' => $claim->reviewer_comment, 'reimbursedAtUtc' => $claim->reimbursed_at_utc?->toISOString(),
            'createdAtUtc' => $claim->created_at_utc?->toISOString(),
        ];
    }

    private function notifyEmployee(
        int $employeeId,
        string $title,
        string $message,
        string $module,
        int $referenceId,
        string $linkUrl,
    ): void {
        $user = User::query()->where('employee_id', $employeeId)->where('is_active', true)->first();
        if ($user === null) {
            return;
        }
        $recent = now()->subSeconds(10);
        $duplicate = \App\Models\NotificationRecord::query()
            ->where('recipient_user_id', $user->id)
            ->where('title', $title)
            ->where('message', $message)
            ->where('module', $module)
            ->where('reference_id', $referenceId)
            ->where('created_at_utc', '>=', $recent)
            ->exists();
        if (! $duplicate) {
            \App\Models\NotificationRecord::query()->create([
                'recipient_user_id' => $user->id, 'title' => $title, 'message' => $message,
                'category' => $module, 'module' => $module, 'reference_id' => $referenceId,
                'link_url' => $linkUrl, 'is_read' => false, 'created_at_utc' => now()->utc(),
            ]);
        }
    }

    private function audit(
        Request $request,
        string $action,
        string $module,
        string $entityType,
        int $entityId,
        ?array $after = null,
    ): void {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user->id, 'actor_email' => $user->email, 'actor_role' => $user->role,
            'action' => $action, 'module' => $module, 'entity_type' => $entityType,
            'entity_id' => (string) $entityId,
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(), 'user_agent' => $request->userAgent(), 'timestamp_utc' => now(),
        ]);
    }
}
