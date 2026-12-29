<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class CandidateRecord extends Model
{
    protected $fillable = [
        'job_opening_id', 'full_name', 'email', 'phone', 'resume_url', 'stage',
        'notes', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return ['created_at_utc' => 'datetime'];
    }
}
