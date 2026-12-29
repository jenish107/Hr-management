<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class SalaryStructure extends Model
{
    protected $fillable = [
        'employee_id', 'currency', 'pay_frequency', 'base_salary_monthly',
        'allowances', 'deductions', 'effective_date', 'is_active',
    ];

    protected function casts(): array
    {
        return [
            'allowances' => 'array',
            'deductions' => 'array',
            'effective_date' => 'date:Y-m-d',
            'is_active' => 'boolean',
        ];
    }
}
