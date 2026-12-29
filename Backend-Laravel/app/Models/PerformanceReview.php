<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class PerformanceReview extends Model
{
    protected $fillable = [
        'employee_id', 'employee_name', 'cycle', 'self_assessment', 'manager_feedback',
        'team_leader_feedback', 'rating', 'status', 'reviewed_by_user_id', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return ['rating' => 'float', 'created_at_utc' => 'datetime'];
    }
}
