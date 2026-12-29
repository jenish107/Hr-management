<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class InterviewSchedule extends Model
{
    protected $fillable = [
        'candidate_id', 'interviewer_name', 'scheduled_at_utc', 'mode', 'feedback', 'status',
    ];

    protected function casts(): array
    {
        return ['scheduled_at_utc' => 'datetime'];
    }
}
