<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class TrainingProgram extends Model
{
    protected $fillable = [
        'title', 'category', 'trainer_name', 'duration_hours', 'start_date', 'status', 'description',
    ];

    protected function casts(): array
    {
        return ['start_date' => 'date:Y-m-d'];
    }
}
