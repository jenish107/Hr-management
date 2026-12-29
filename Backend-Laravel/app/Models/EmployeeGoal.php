<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class EmployeeGoal extends Model
{
    protected $fillable = [
        'employee_id', 'title', 'description', 'period', 'progress_percent', 'status', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return ['created_at_utc' => 'datetime'];
    }
}
