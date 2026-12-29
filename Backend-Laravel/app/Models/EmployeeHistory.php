<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class EmployeeHistory extends Model
{
    protected $table = 'employee_history';

    protected $fillable = [
        'employee_id',
        'event_type',
        'summary',
        'before_json',
        'after_json',
        'actor_user_id',
        'actor_email',
        'timestamp_utc',
    ];

    protected function casts(): array
    {
        return [
            'timestamp_utc' => 'datetime',
        ];
    }
}
