<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class JobOpening extends Model
{
    protected $fillable = [
        'title', 'department_name', 'department_id', 'location', 'employment_type',
        'open_positions', 'description', 'status', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return ['created_at_utc' => 'datetime'];
    }
}
