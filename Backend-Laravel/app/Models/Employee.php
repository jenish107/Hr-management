<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;
use Illuminate\Database\Eloquent\Relations\HasMany;

class Employee extends Model
{
    protected $fillable = [
        'employee_code',
        'first_name',
        'last_name',
        'email',
        'personal_email',
        'phone',
        'date_of_birth',
        'gender',
        'profile_image_url',
        'address',
        'emergency_contacts',
        'job_title',
        'department_id',
        'designation_id',
        'team_name',
        'branch',
        'manager_id',
        'team_leader_id',
        'employment_type',
        'location',
        'country',
        'payroll_currency',
        'hire_date',
        'probation_end_date',
        'confirmation_date',
        'resignation_date',
        'termination_date',
        'exit_reason',
        'salary',
        'status',
    ];

    protected function casts(): array
    {
        return [
            'date_of_birth' => 'date:Y-m-d',
            'address' => 'array',
            'emergency_contacts' => 'array',
            'hire_date' => 'date:Y-m-d',
            'probation_end_date' => 'date:Y-m-d',
            'confirmation_date' => 'date:Y-m-d',
            'resignation_date' => 'date:Y-m-d',
            'termination_date' => 'date:Y-m-d',
            'salary' => 'float',
        ];
    }

    public function department(): BelongsTo
    {
        return $this->belongsTo(Department::class);
    }

    public function designation(): BelongsTo
    {
        return $this->belongsTo(Designation::class);
    }

    public function manager(): BelongsTo
    {
        return $this->belongsTo(self::class, 'manager_id');
    }

    public function teamLeader(): BelongsTo
    {
        return $this->belongsTo(self::class, 'team_leader_id');
    }

    public function attendanceRecords(): HasMany
    {
        return $this->hasMany(AttendanceRecord::class);
    }

    public function leaveRequests(): HasMany
    {
        return $this->hasMany(LeaveRequest::class);
    }
}
