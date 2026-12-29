<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;

class LeaveRequest extends Model
{
    protected $fillable = [
        'employee_id',
        'leave_type',
        'start_date',
        'end_date',
        'reason',
        'status',
        'leave_type_id',
        'is_half_day',
        'half_day_session',
        'calculated_days',
        'supporting_document_url',
        'approval_instance_id',
        'cancelled_at_utc',
        'reviewed_by',
        'reviewer_note',
    ];

    protected function casts(): array
    {
        return [
            'start_date' => 'date:Y-m-d',
            'end_date' => 'date:Y-m-d',
            'is_half_day' => 'boolean',
            'calculated_days' => 'float',
            'cancelled_at_utc' => 'datetime',
        ];
    }

    public function employee(): BelongsTo
    {
        return $this->belongsTo(Employee::class);
    }
}
