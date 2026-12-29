<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;

class AttendanceCorrection extends Model
{
    protected $table = 'attendance_corrections';

    protected $fillable = [
        'employee_id',
        'attendance_record_id',
        'date',
        'requested_check_in_time',
        'requested_check_out_time',
        'requested_status',
        'reason',
        'supporting_document_url',
        'status',
        'reviewed_by_user_id',
        'reviewed_by_name',
        'reviewer_comment',
        'reviewed_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'date' => 'date:Y-m-d',
            'reviewed_at_utc' => 'datetime',
        ];
    }

    public function employee(): BelongsTo
    {
        return $this->belongsTo(Employee::class);
    }

    public function attendanceRecord(): BelongsTo
    {
        return $this->belongsTo(AttendanceRecord::class);
    }
}
