<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;

class AttendanceRecord extends Model
{
    protected $fillable = [
        'employee_id',
        'date',
        'check_in_time',
        'check_out_time',
        'check_in_utc',
        'check_out_utc',
        'timezone',
        'method',
        'shift_id',
        'shift_name',
        'breaks',
        'total_break_minutes',
        'worked_minutes',
        'overtime_minutes',
        'is_late',
        'late_by_minutes',
        'early_departure_minutes',
        'check_in_location',
        'check_out_location',
        'status',
        'notes',
    ];

    protected function casts(): array
    {
        return [
            'date' => 'date:Y-m-d',
            'check_in_utc' => 'datetime',
            'check_out_utc' => 'datetime',
            'breaks' => 'array',
            'is_late' => 'boolean',
            'check_in_location' => 'array',
            'check_out_location' => 'array',
            'total_break_minutes' => 'integer',
            'worked_minutes' => 'integer',
            'overtime_minutes' => 'integer',
            'late_by_minutes' => 'integer',
            'early_departure_minutes' => 'integer',
        ];
    }

    public function employee(): BelongsTo
    {
        return $this->belongsTo(Employee::class);
    }
}
