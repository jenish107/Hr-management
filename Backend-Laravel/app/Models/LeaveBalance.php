<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class LeaveBalance extends Model
{
    protected $fillable = [
        'employee_id',
        'leave_type_id',
        'leave_type_code',
        'leave_type_name',
        'year',
        'allocated_days',
        'used_days',
        'pending_days',
    ];

    protected function casts(): array
    {
        return [
            'year' => 'integer',
            'allocated_days' => 'float',
            'used_days' => 'float',
            'pending_days' => 'float',
        ];
    }

    protected $appends = ['available_days'];

    public function getAvailableDaysAttribute(): float
    {
        return max(0, $this->allocated_days - $this->used_days - $this->pending_days);
    }
}
