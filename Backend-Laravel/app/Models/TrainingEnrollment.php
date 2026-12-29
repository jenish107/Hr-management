<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class TrainingEnrollment extends Model
{
    protected $fillable = [
        'program_id', 'employee_id', 'employee_name', 'status', 'completion_percent', 'feedback',
        'certificate_url', 'enrolled_at_utc', 'completed_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'enrolled_at_utc' => 'datetime',
            'completed_at_utc' => 'datetime',
        ];
    }
}
