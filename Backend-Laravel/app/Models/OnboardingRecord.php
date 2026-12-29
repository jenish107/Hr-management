<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;
use Illuminate\Database\Eloquent\Relations\HasMany;

class OnboardingRecord extends Model
{
    protected $fillable = [
        'first_name', 'last_name', 'email', 'personal_email', 'phone', 'date_of_birth', 'job_title',
        'department_id', 'designation_id', 'manager_id', 'employment_type', 'location', 'country',
        'payroll_currency', 'joining_date', 'offered_salary', 'status', 'completion_percent',
        'approval_instance_id', 'created_employee_id', 'document_ids', 'notes', 'rejection_reason',
        'created_by_user_id', 'created_at_utc', 'updated_at_utc', 'approved_at_utc', 'completed_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'date_of_birth' => 'date:Y-m-d',
            'joining_date' => 'date:Y-m-d',
            'offered_salary' => 'float',
            'document_ids' => 'array',
            'created_at_utc' => 'datetime',
            'updated_at_utc' => 'datetime',
            'approved_at_utc' => 'datetime',
            'completed_at_utc' => 'datetime',
        ];
    }

    public function tasks(): HasMany
    {
        return $this->hasMany(OnboardingTask::class, 'onboarding_id');
    }

    public function department(): BelongsTo
    {
        return $this->belongsTo(Department::class);
    }

    public function manager(): BelongsTo
    {
        return $this->belongsTo(Employee::class, 'manager_id');
    }
}
