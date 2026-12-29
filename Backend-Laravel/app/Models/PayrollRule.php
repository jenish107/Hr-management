<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class PayrollRule extends Model
{
    protected $fillable = [
        'country', 'currency', 'effective_date', 'pay_frequency', 'tax_brackets',
        'employee_contribution_percent', 'employer_contribution_percent', 'overtime_multiplier',
        'standard_working_days_per_month', 'standard_hours_per_day', 'is_active',
    ];

    protected function casts(): array
    {
        return [
            'effective_date' => 'date:Y-m-d',
            'tax_brackets' => 'array',
            'is_active' => 'boolean',
        ];
    }
}
