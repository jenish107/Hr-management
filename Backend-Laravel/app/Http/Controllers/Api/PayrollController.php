<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\ApprovalInstance;
use App\Models\ApprovalWorkflow;
use App\Models\AuditLog;
use App\Models\AttendanceRecord;
use App\Models\CompanySettings;
use App\Models\Employee;
use App\Models\ExchangeRate;
use App\Models\LeaveRequest;
use App\Models\PayrollItem;
use App\Models\PayrollRule;
use App\Models\PayrollRun;
use App\Models\Role;
use App\Models\SalaryStructure;
use App\Models\User;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Carbon;
use Illuminate\Support\Facades\DB;
use Illuminate\Validation\Rule;
use Symfony\Component\HttpFoundation\Response;

class PayrollController extends Controller
{
    public function rules(): JsonResponse
    {
        return response()->json(PayrollRule::query()->orderBy('country')->orderByDesc('effective_date')->get()
            ->map(fn (PayrollRule $rule): array => $this->ruleToApi($rule)));
    }

    public function createRule(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'country' => ['required', 'string', 'max:80'],
            'currency' => ['required', 'string', 'max:8'],
            'effectiveDate' => ['required', 'date'],
            'payFrequency' => ['sometimes', 'string', 'max:20'],
            'taxBrackets' => ['sometimes', 'array'],
            'taxBrackets.*.minAmount' => ['required_with:taxBrackets', 'numeric', 'min:0'],
            'taxBrackets.*.maxAmount' => ['nullable', 'numeric', 'gt:taxBrackets.*.minAmount'],
            'taxBrackets.*.ratePercent' => ['required_with:taxBrackets', 'numeric', 'between:0,100'],
            'employeeContributionPercent' => ['sometimes', 'numeric', 'between:0,100'],
            'employerContributionPercent' => ['sometimes', 'numeric', 'between:0,100'],
            'overtimeMultiplier' => ['sometimes', 'numeric', 'min:0'],
            'standardWorkingDaysPerMonth' => ['sometimes', 'integer', 'min:1', 'max:31'],
            'standardHoursPerDay' => ['sometimes', 'integer', 'min:1', 'max:24'],
            'isActive' => ['sometimes', 'boolean'],
        ]);
        $rule = PayrollRule::query()->create([
            'country' => trim($validated['country']),
            'currency' => strtoupper(trim($validated['currency'])),
            'effective_date' => $validated['effectiveDate'],
            'pay_frequency' => $validated['payFrequency'] ?? 'Monthly',
            'tax_brackets' => $validated['taxBrackets'] ?? [],
            'employee_contribution_percent' => $validated['employeeContributionPercent'] ?? 0,
            'employer_contribution_percent' => $validated['employerContributionPercent'] ?? 0,
            'overtime_multiplier' => $validated['overtimeMultiplier'] ?? 1.5,
            'standard_working_days_per_month' => $validated['standardWorkingDaysPerMonth'] ?? 22,
            'standard_hours_per_day' => $validated['standardHoursPerDay'] ?? 8,
            'is_active' => $validated['isActive'] ?? true,
        ]);
        $this->audit($request, 'payroll.rule_created', 'PayrollRule', $rule->id, [
            'country' => $rule->country, 'currency' => $rule->currency, 'effectiveDate' => $rule->effective_date,
        ]);

        return response()->json($this->ruleToApi($rule));
    }

    public function exchangeRates(): JsonResponse
    {
        return response()->json(ExchangeRate::query()->orderByDesc('effective_date')->get()
            ->map(fn (ExchangeRate $rate): array => $this->rateToApi($rate)));
    }

    public function createExchangeRate(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'fromCurrency' => ['required', 'string', 'max:8'],
            'toCurrency' => ['required', 'string', 'max:8'],
            'rate' => ['required', 'numeric', 'gt:0'],
            'effectiveDate' => ['required', 'date'],
            'source' => ['required', 'string', 'max:80'],
        ]);
        $rate = ExchangeRate::query()->create([
            'from_currency' => strtoupper(trim($validated['fromCurrency'])),
            'to_currency' => strtoupper(trim($validated['toCurrency'])),
            'rate' => $validated['rate'],
            'effective_date' => $validated['effectiveDate'],
            'source' => trim($validated['source']),
        ]);
        $this->audit($request, 'payroll.fx_rate_added', 'ExchangeRate', $rate->id, [
            'fromCurrency' => $rate->from_currency, 'toCurrency' => $rate->to_currency,
            'rate' => $rate->rate, 'source' => $rate->source,
        ]);

        return response()->json($this->rateToApi($rate));
    }

    public function salaryStructures(Request $request): JsonResponse
    {
        $validated = $request->validate(['employeeId' => ['sometimes', 'integer', 'exists:employees,id']]);
        $query = SalaryStructure::query()->orderByDesc('effective_date');
        if (isset($validated['employeeId'])) {
            $query->where('employee_id', $validated['employeeId']);
        }

        return response()->json($query->get()->map(fn (SalaryStructure $structure): array => $this->structureToApi($structure)));
    }

    public function upsertSalaryStructure(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'employeeId' => ['required', 'integer', 'exists:employees,id'],
            'currency' => ['required', 'string', 'max:8'],
            'payFrequency' => ['sometimes', 'string', 'max:20'],
            'baseSalaryMonthly' => ['required', 'numeric', 'min:0'],
            'allowances' => ['sometimes', 'array'],
            'allowances.*.name' => ['required_with:allowances', 'string', 'max:80'],
            'allowances.*.amount' => ['required_with:allowances', 'numeric'],
            'allowances.*.isPercentageOfBase' => ['sometimes', 'boolean'],
            'allowances.*.isTaxable' => ['sometimes', 'boolean'],
            'deductions' => ['sometimes', 'array'],
            'deductions.*.name' => ['required_with:deductions', 'string', 'max:80'],
            'deductions.*.amount' => ['required_with:deductions', 'numeric'],
            'deductions.*.isPercentageOfBase' => ['sometimes', 'boolean'],
            'deductions.*.isTaxable' => ['sometimes', 'boolean'],
            'effectiveDate' => ['required', 'date'],
        ]);
        $structure = DB::transaction(function () use ($validated): SalaryStructure {
            SalaryStructure::query()->where('employee_id', $validated['employeeId'])
                ->where('is_active', true)->update(['is_active' => false]);

            return SalaryStructure::query()->create([
                'employee_id' => $validated['employeeId'],
                'currency' => strtoupper(trim($validated['currency'])),
                'pay_frequency' => $validated['payFrequency'] ?? 'Monthly',
                'base_salary_monthly' => $validated['baseSalaryMonthly'],
                'allowances' => $validated['allowances'] ?? [],
                'deductions' => $validated['deductions'] ?? [],
                'effective_date' => $validated['effectiveDate'],
                'is_active' => true,
            ]);
        });
        $this->audit($request, 'payroll.structure_updated', 'SalaryStructure', $structure->id, [
            'employeeId' => $structure->employee_id, 'currency' => $structure->currency,
            'baseSalaryMonthly' => $structure->base_salary_monthly,
        ]);

        return response()->json($this->structureToApi($structure));
    }

    public function runs(): JsonResponse
    {
        return response()->json(PayrollRun::query()->orderByDesc('year')->orderByDesc('month')->get()
            ->map(fn (PayrollRun $run): array => $this->runToApi($run)));
    }

    public function runItems(int $id): JsonResponse
    {
        return response()->json(PayrollItem::query()->where('payroll_run_id', $id)->orderBy('employee_id')->get()
            ->map(fn (PayrollItem $item): array => $this->itemToApi($item)));
    }

    public function generateRun(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'year' => ['required', 'integer', 'between:2020,2100'],
            'month' => ['required', 'integer', 'between:1,12'],
            'payFrequency' => ['sometimes', 'string', 'max:20'],
            'submitForApproval' => ['sometimes', 'boolean'],
        ]);
        $actor = $request->user();
        $frequency = $validated['payFrequency'] ?? 'Monthly';
        $periodCode = sprintf('%04d-%02d', $validated['year'], $validated['month']);
        $existing = PayrollRun::query()->where('period_code', $periodCode)->where('pay_frequency', $frequency)->first();
        if ($existing !== null) {
            $message = in_array($existing->status, ['Approved', 'Paid'], true)
                ? "Payroll run for {$periodCode} ({$frequency}) is already finalized and cannot be modified."
                : "Payroll run for {$periodCode} ({$frequency}) already exists (ID #{$existing->id}).";

            return response()->json(['message' => $message], 409);
        }

        $run = DB::transaction(function () use ($validated, $actor, $frequency, $periodCode): PayrollRun {
            $periodStart = Carbon::create($validated['year'], $validated['month'], 1)->startOfDay();
            $periodEnd = $periodStart->copy()->endOfMonth();
            $baseCurrency = strtoupper(CompanySettings::query()->value('default_currency') ?: 'USD');
            $run = PayrollRun::query()->create([
                'period_code' => $periodCode,
                'year' => $validated['year'],
                'month' => $validated['month'],
                'pay_frequency' => $frequency,
                'base_currency' => $baseCurrency,
                'status' => ($validated['submitForApproval'] ?? false) ? 'PendingApproval' : 'Draft',
                'created_by_user_id' => $actor->id,
            ]);
            $employees = Employee::query()
                ->whereNotIn('status', ['Inactive', 'Terminated', 'Resigned'])
                ->orderBy('id')
                ->get();
            $rules = PayrollRule::query()->where('is_active', true)->whereDate('effective_date', '<=', $periodEnd)
                ->orderByDesc('effective_date')->get();
            $structures = SalaryStructure::query()->where('is_active', true)->orderByDesc('effective_date')
                ->get()->unique('employee_id')->keyBy('employee_id');
            $overtimeByEmployee = AttendanceRecord::query()->whereBetween('date', [
                $periodStart->toDateString(), $periodEnd->toDateString(),
            ])->where('overtime_minutes', '>', 0)->selectRaw('employee_id, SUM(overtime_minutes) as total_minutes')
                ->groupBy('employee_id')->pluck('total_minutes', 'employee_id');
            $unpaidLeaveRows = LeaveRequest::query()->whereIn('leave_type', ['Unpaid', 'UNPAID'])
                ->where('status', 'Approved')->whereDate('start_date', '<=', $periodEnd)
                ->whereDate('end_date', '>=', $periodStart)->get()->groupBy('employee_id');
            $rates = ExchangeRate::query()->whereDate('effective_date', '<=', $periodEnd)->orderByDesc('effective_date')->get();
            $items = [];
            $grossTotal = $netTotal = $taxTotal = 0.0;

            foreach ($employees as $employee) {
                $country = $employee->country ?: 'United States';
                $rule = $rules->first(fn (PayrollRule $candidate): bool => $candidate->country === $country) ?? $rules->first();
                $structure = $structures->get($employee->id);
                $currency = $structure?->currency ?? $rule?->currency ?? ($employee->payroll_currency ?: $baseCurrency);
                $baseSalary = $structure !== null ? (float) $structure->base_salary_monthly : $this->money((float) $employee->salary / 12);
                $allowancesTotal = $taxableAllowances = $otherDeductions = 0.0;
                foreach ($structure?->allowances ?? [] as $allowance) {
                    $amount = ($allowance['isPercentageOfBase'] ?? false)
                        ? $this->money($baseSalary * ((float) $allowance['amount'] / 100))
                        : $this->money((float) $allowance['amount']);
                    $allowancesTotal += $amount;
                    if ($allowance['isTaxable'] ?? true) {
                        $taxableAllowances += $amount;
                    }
                }
                foreach ($structure?->deductions ?? [] as $deduction) {
                    $otherDeductions += ($deduction['isPercentageOfBase'] ?? false)
                        ? $this->money($baseSalary * ((float) $deduction['amount'] / 100))
                        : $this->money((float) $deduction['amount']);
                }
                $overtimeMinutes = (int) ($overtimeByEmployee[$employee->id] ?? 0);
                $workingDays = max(1, (int) ($rule?->standard_working_days_per_month ?? 22));
                $hoursPerDay = max(1, (int) ($rule?->standard_hours_per_day ?? 8));
                $overtimePay = $this->money(($overtimeMinutes / 60) * ($baseSalary / ($workingDays * $hoursPerDay))
                    * (float) ($rule?->overtime_multiplier ?? 1.5));
                $unpaidDays = 0.0;
                foreach ($unpaidLeaveRows->get($employee->id, collect()) as $leave) {
                    $start = max($periodStart->timestamp, Carbon::parse($leave->start_date)->timestamp);
                    $end = min($periodEnd->timestamp, Carbon::parse($leave->end_date)->timestamp);
                    $unpaidDays += $leave->is_half_day ? 0.5 : max(1, (int) (($end - $start) / 86400) + 1);
                }
                $unpaidDeduction = $this->money($unpaidDays * ($baseSalary / $workingDays));
                $gross = $this->money($baseSalary + $allowancesTotal + $overtimePay - $unpaidDeduction);
                $taxableGross = max(0, $baseSalary + $taxableAllowances + $overtimePay - $unpaidDeduction);
                $tax = $rule !== null ? $this->progressiveTax($taxableGross, $rule->tax_brackets ?? []) : 0.0;
                $employeeContribution = $rule !== null
                    ? $this->money($gross * ((float) $rule->employee_contribution_percent / 100)) : 0.0;
                $employerContribution = $rule !== null
                    ? $this->money($gross * ((float) $rule->employer_contribution_percent / 100)) : 0.0;
                $deductionsTotal = $this->money($tax + $employeeContribution + $otherDeductions);
                $net = $this->money(max(0, $gross - $deductionsTotal));
                $rate = 1.0;
                $rateDate = $periodEnd->toDateString();
                $rateSource = 'Identity';
                if (strtoupper($currency) !== $baseCurrency) {
                    $matched = $rates->first(fn (ExchangeRate $candidate): bool =>
                        $candidate->from_currency === strtoupper($currency) && $candidate->to_currency === $baseCurrency);
                    if ($matched !== null) {
                        $rate = (float) $matched->rate;
                        $rateDate = $matched->effective_date->toDateString();
                        $rateSource = $matched->source;
                    } else {
                        $rateSource = 'Fallback-MissingRate';
                    }
                }
                $grossBase = $this->money($gross * $rate);
                $netBase = $this->money($net * $rate);
                $taxBase = $this->money($tax * $rate);
                $grossTotal += $grossBase;
                $netTotal += $netBase;
                $taxTotal += $taxBase;
                $items[] = [
                    'employee_id' => $employee->id,
                    'employee_code' => $employee->employee_code,
                    'employee_name' => trim($employee->first_name.' '.$employee->last_name),
                    'country' => $country,
                    'currency' => $currency,
                    'exchange_rate_used' => $rate,
                    'exchange_rate_date' => $rateDate,
                    'exchange_rate_source' => $rateSource,
                    'base_salary' => $baseSalary,
                    'allowances_total' => $allowancesTotal,
                    'overtime_minutes' => $overtimeMinutes,
                    'overtime_pay' => $overtimePay,
                    'unpaid_leave_days' => $unpaidDays,
                    'unpaid_leave_deduction' => $unpaidDeduction,
                    'gross_salary' => $gross,
                    'tax_amount' => $tax,
                    'statutory_contribution' => $employeeContribution,
                    'employer_contribution' => $employerContribution,
                    'deductions_total' => $deductionsTotal,
                    'net_salary' => $net,
                    'net_salary_in_base_currency' => $netBase,
                    'rule_id_snapshot' => $rule?->id,
                    'rule_effective_date_snapshot' => $rule?->effective_date?->toDateString(),
                    'is_finalized' => false,
                ];
            }

            $run->update([
                'total_gross_base_currency' => $this->money($grossTotal),
                'total_net_base_currency' => $this->money($netTotal),
                'total_tax_base_currency' => $this->money($taxTotal),
                'item_count' => count($items),
            ]);
            foreach ($items as $item) {
                $run->items()->create($item);
            }
            if (($validated['submitForApproval'] ?? false) === true) {
                $run->update(['approval_instance_id' => $this->startApprovalInstance($run, $actor)]);
            }

            return $run->fresh();
        });
        $this->audit($request, 'payroll.run_generated', 'PayrollRun', $run->id, [
            'periodCode' => $run->period_code, 'itemCount' => $run->item_count,
            'totalNetBaseCurrency' => $run->total_net_base_currency,
        ]);

        return response()->json($this->runToApi($run));
    }

    public function reviewRun(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'status' => ['required', 'string', Rule::in(['Draft', 'PendingApproval', 'Approved', 'Paid', 'Rejected'])],
            'comment' => ['sometimes', 'nullable', 'string', 'max:240'],
        ]);
        $result = DB::transaction(function () use ($id, $validated): array {
            $run = PayrollRun::query()->lockForUpdate()->find($id);
            if ($run === null) {
                return ['status' => 404];
            }
            if (! in_array($run->status, ['Draft', 'PendingApproval'], true)) {
                return ['status' => 409, 'message' => "Payroll run is already finalized ({$run->status}) and cannot be modified."];
            }
            $finalizing = in_array($validated['status'], ['Approved', 'Paid'], true);
            $run->update([
                'status' => $validated['status'],
                'finalized_at_utc' => $finalizing ? now()->utc() : null,
            ]);
            if ($finalizing) {
                $run->items()->update(['is_finalized' => true]);
            }

            return ['run' => $run->fresh()];
        });
        if (isset($result['status'])) {
            if ($result['status'] === 404) {
                return response()->json(['message' => 'Not Found'], 404);
            }

            return response()->json(['message' => $result['message']], $result['status']);
        }
        $run = $result['run'];
        $this->audit($request, 'payroll.run_'.strtolower($run->status), 'PayrollRun', $run->id, [
            'status' => $run->status, 'comment' => $validated['comment'] ?? null,
        ]);

        return response()->json($this->runToApi($run));
    }

    public function myPayslips(Request $request): JsonResponse
    {
        $user = $request->user();
        $employeeId = $user->employee_id ?? Employee::query()->where('email', $user->email)->value('id');
        if ($employeeId === null) {
            return response()->json([]);
        }

        return response()->json(PayrollItem::query()->where('employee_id', $employeeId)->orderByDesc('created_at')->get()
            ->map(fn (PayrollItem $item): array => $this->itemToApi($item)));
    }

    public function payslip(Request $request, int $id): Response|JsonResponse
    {
        $item = PayrollItem::query()->find($id);
        if ($item === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $actor = $request->user();
        $canViewAll = $actor->role === 'SuperAdmin' || Role::query()->with('permissions')
            ->where('code', $actor->role)->first()?->permissions->contains('key', 'payroll.view');
        $ownEmployeeId = $actor->employee_id ?? Employee::query()->where('email', $actor->email)->value('id');
        if (! $canViewAll && (int) $item->employee_id !== (int) $ownEmployeeId) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $run = PayrollRun::query()->find($item->payroll_run_id);
        $companyName = CompanySettings::query()->value('company_name') ?: 'PeoplePulse HR';
        $html = $this->renderPayslip($item, $run, $companyName);

        return response($html, 200)->header('Content-Type', 'text/html; charset=utf-8');
    }

    private function progressiveTax(float $taxableIncome, array $brackets): float
    {
        if ($taxableIncome <= 0 || $brackets === []) {
            return 0.0;
        }
        usort($brackets, fn (array $a, array $b): int => (float) $a['minAmount'] <=> (float) $b['minAmount']);
        $tax = 0.0;
        foreach ($brackets as $bracket) {
            if ($taxableIncome <= (float) $bracket['minAmount']) {
                continue;
            }
            $upper = $bracket['maxAmount'] === null ? $taxableIncome : (float) $bracket['maxAmount'];
            $slice = min($taxableIncome, $upper) - (float) $bracket['minAmount'];
            if ($slice > 0) {
                $tax += $slice * ((float) $bracket['ratePercent'] / 100);
            }
        }

        return $this->money($tax);
    }

    private function money(float $value): float
    {
        return round($value, 2, PHP_ROUND_HALF_UP);
    }

    private function startApprovalInstance(PayrollRun $run, User $actor): ?int
    {
        $workflow = ApprovalWorkflow::query()->with('steps')
            ->where('module', 'Payroll')->where('is_active', true)->orderByDesc('department_id')->first();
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
            'module' => 'Payroll',
            'entity_type' => 'PayrollRun',
            'entity_id' => $run->id,
            'requester_user_id' => $actor->id,
            'current_step_order' => min(array_column($snapshots, 'stepOrder')),
            'status' => 'Pending',
            'step_snapshots' => $snapshots,
        ])->id;
    }

    private function ruleToApi(PayrollRule $rule): array
    {
        return [
            'id' => $rule->id, 'country' => $rule->country, 'currency' => $rule->currency,
            'effectiveDate' => $rule->effective_date->toDateString(), 'payFrequency' => $rule->pay_frequency,
            'taxBrackets' => $rule->tax_brackets,
            'employeeContributionPercent' => (float) $rule->employee_contribution_percent,
            'employerContributionPercent' => (float) $rule->employer_contribution_percent,
            'overtimeMultiplier' => (float) $rule->overtime_multiplier,
            'standardWorkingDaysPerMonth' => $rule->standard_working_days_per_month,
            'standardHoursPerDay' => $rule->standard_hours_per_day, 'isActive' => $rule->is_active,
        ];
    }

    private function rateToApi(ExchangeRate $rate): array
    {
        return [
            'id' => $rate->id, 'fromCurrency' => $rate->from_currency, 'toCurrency' => $rate->to_currency,
            'rate' => (float) $rate->rate, 'effectiveDate' => $rate->effective_date->toDateString(),
            'source' => $rate->source, 'createdAtUtc' => $rate->created_at?->toISOString(),
        ];
    }

    private function structureToApi(SalaryStructure $structure): array
    {
        return [
            'id' => $structure->id, 'employeeId' => $structure->employee_id, 'currency' => $structure->currency,
            'payFrequency' => $structure->pay_frequency, 'baseSalaryMonthly' => (float) $structure->base_salary_monthly,
            'allowances' => $structure->allowances, 'deductions' => $structure->deductions,
            'effectiveDate' => $structure->effective_date->toDateString(), 'isActive' => $structure->is_active,
        ];
    }

    private function runToApi(PayrollRun $run): array
    {
        return [
            'id' => $run->id, 'periodCode' => $run->period_code, 'year' => $run->year, 'month' => $run->month,
            'payFrequency' => $run->pay_frequency, 'baseCurrency' => $run->base_currency, 'status' => $run->status,
            'totalGrossBaseCurrency' => (float) $run->total_gross_base_currency,
            'totalNetBaseCurrency' => (float) $run->total_net_base_currency,
            'totalTaxBaseCurrency' => (float) $run->total_tax_base_currency,
            'itemCount' => $run->item_count, 'approvalInstanceId' => $run->approval_instance_id,
            'createdByUserId' => $run->created_by_user_id, 'createdAtUtc' => $run->created_at?->toISOString(),
            'finalizedAtUtc' => $run->finalized_at_utc?->toISOString(),
        ];
    }

    private function itemToApi(PayrollItem $item): array
    {
        return [
            'id' => $item->id, 'payrollRunId' => $item->payroll_run_id, 'employeeId' => $item->employee_id,
            'employeeCode' => $item->employee_code, 'employeeName' => $item->employee_name, 'country' => $item->country,
            'currency' => $item->currency, 'exchangeRateUsed' => (float) $item->exchange_rate_used,
            'exchangeRateDate' => $item->exchange_rate_date->toDateString(), 'exchangeRateSource' => $item->exchange_rate_source,
            'baseSalary' => (float) $item->base_salary, 'allowancesTotal' => (float) $item->allowances_total,
            'bonuses' => (float) $item->bonuses, 'overtimeMinutes' => $item->overtime_minutes,
            'overtimePay' => (float) $item->overtime_pay, 'unpaidLeaveDays' => (float) $item->unpaid_leave_days,
            'unpaidLeaveDeduction' => (float) $item->unpaid_leave_deduction, 'grossSalary' => (float) $item->gross_salary,
            'taxAmount' => (float) $item->tax_amount, 'statutoryContribution' => (float) $item->statutory_contribution,
            'employerContribution' => (float) $item->employer_contribution, 'deductionsTotal' => (float) $item->deductions_total,
            'netSalary' => (float) $item->net_salary, 'netSalaryInBaseCurrency' => (float) $item->net_salary_in_base_currency,
            'ruleIdSnapshot' => $item->rule_id_snapshot,
            'ruleEffectiveDateSnapshot' => $item->rule_effective_date_snapshot?->toDateString(),
            'isFinalized' => $item->is_finalized, 'createdAtUtc' => $item->created_at?->toISOString(),
        ];
    }

    private function renderPayslip(PayrollItem $item, ?PayrollRun $run, string $companyName): string
    {
        $e = fn (?string $value): string => e($value ?? '');
        $period = $run?->period_code ?? 'N/A';

        return '<!DOCTYPE html><html><head><meta charset="utf-8"><title>Payslip '.$e($item->employee_code).' '.$e($period).'</title>'
            .'<style>body{font-family:Arial,sans-serif;max-width:720px;margin:24px auto;color:#111}table{width:100%;border-collapse:collapse;margin-top:16px}th,td{border:1px solid #ddd;padding:8px;text-align:left}.num{text-align:right}</style>'
            .'</head><body><h2>'.$e($companyName).' - Payslip</h2>'
            .'<p><strong>Period:</strong> '.$e($period).' | <strong>Status:</strong> '.$e($run?->status).'</p>'
            .'<p><strong>Employee:</strong> '.$e($item->employee_name).' ('.$e($item->employee_code).') | <strong>Country:</strong> '.$e($item->country).'</p>'
            .'<table><tr><th>Component</th><th class="num">Amount ('.$e($item->currency).')</th></tr>'
            .'<tr><td>Base Salary</td><td class="num">'.number_format((float) $item->base_salary, 2).'</td></tr>'
            .'<tr><td>Allowances</td><td class="num">'.number_format((float) $item->allowances_total, 2).'</td></tr>'
            .'<tr><td>Overtime Pay ('.$item->overtime_minutes.' min)</td><td class="num">'.number_format((float) $item->overtime_pay, 2).'</td></tr>'
            .'<tr><td>Unpaid Leave Deduction ('.$item->unpaid_leave_days.' days)</td><td class="num">-'.number_format((float) $item->unpaid_leave_deduction, 2).'</td></tr>'
            .'<tr><th>Gross Salary</th><th class="num">'.number_format((float) $item->gross_salary, 2).'</th></tr>'
            .'<tr><td>Income Tax</td><td class="num">-'.number_format((float) $item->tax_amount, 2).'</td></tr>'
            .'<tr><td>Statutory Contribution</td><td class="num">-'.number_format((float) $item->statutory_contribution, 2).'</td></tr>'
            .'<tr><th>Net Salary</th><th class="num">'.number_format((float) $item->net_salary, 2).'</th></tr></table></body></html>';
    }

    private function audit(Request $request, string $action, string $entityType, int $entityId, array $after): void
    {
        $actor = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $actor->id, 'actor_email' => $actor->email, 'actor_role' => $actor->role,
            'action' => $action, 'module' => 'Payroll', 'entity_type' => $entityType, 'entity_id' => (string) $entityId,
            'after_json' => json_encode($after, JSON_THROW_ON_ERROR), 'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(), 'timestamp_utc' => now(),
        ]);
    }
}
