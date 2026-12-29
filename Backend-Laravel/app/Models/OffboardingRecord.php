<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;
use Illuminate\Database\Eloquent\Relations\HasMany;

class OffboardingRecord extends Model
{
    protected $fillable = [
        'employee_id', 'type', 'resignation_date', 'last_working_day', 'notice_period_days',
        'reason', 'notes', 'status', 'clearance_percent', 'settlement_status',
        'final_settlement_amount', 'account_deactivated', 'account_deactivated_at_utc',
        'approval_instance_id', 'exit_interview', 'rejection_reason', 'created_by_user_id',
        'created_at_utc', 'updated_at_utc', 'approved_at_utc', 'completed_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'resignation_date' => 'date:Y-m-d',
            'last_working_day' => 'date:Y-m-d',
            'final_settlement_amount' => 'float',
            'account_deactivated' => 'boolean',
            'account_deactivated_at_utc' => 'datetime',
            'exit_interview' => 'array',
            'created_at_utc' => 'datetime',
            'updated_at_utc' => 'datetime',
            'approved_at_utc' => 'datetime',
            'completed_at_utc' => 'datetime',
        ];
    }

    public function tasks(): HasMany
    {
        return $this->hasMany(OffboardingTask::class, 'offboarding_id');
    }

    public function employee(): BelongsTo
    {
        return $this->belongsTo(Employee::class);
    }
}
