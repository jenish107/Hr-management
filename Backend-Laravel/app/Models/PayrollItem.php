<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class PayrollItem extends Model
{
    protected $fillable = [
        'payroll_run_id', 'employee_id', 'employee_code', 'employee_name', 'country', 'currency',
        'exchange_rate_used', 'exchange_rate_date', 'exchange_rate_source', 'base_salary',
        'allowances_total', 'bonuses', 'overtime_minutes', 'overtime_pay', 'unpaid_leave_days',
        'unpaid_leave_deduction', 'gross_salary', 'tax_amount', 'statutory_contribution',
        'employer_contribution', 'deductions_total', 'net_salary', 'net_salary_in_base_currency',
        'rule_id_snapshot', 'rule_effective_date_snapshot', 'is_finalized',
    ];

    protected function casts(): array
    {
        return [
            'exchange_rate_date' => 'date:Y-m-d',
            'rule_effective_date_snapshot' => 'date:Y-m-d',
            'is_finalized' => 'boolean',
        ];
    }
}
