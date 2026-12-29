<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class OffboardingTask extends Model
{
    protected $fillable = [
        'offboarding_id', 'title', 'description', 'category', 'assigned_to_employee_id',
        'assigned_to_name', 'due_date', 'status', 'is_required', 'completion_notes',
        'completed_at_utc', 'completed_by_user_id', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'due_date' => 'date:Y-m-d',
            'is_required' => 'boolean',
            'completed_at_utc' => 'datetime',
            'created_at_utc' => 'datetime',
        ];
    }
}
