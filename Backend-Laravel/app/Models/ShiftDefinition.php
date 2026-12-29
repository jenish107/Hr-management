<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;

class ShiftDefinition extends Model
{
    protected $table = 'shifts';

    protected $fillable = [
        'name',
        'code',
        'start_time',
        'end_time',
        'is_overnight',
        'is_flexible',
        'grace_period_minutes',
        'half_day_hours_threshold',
        'full_day_hours',
        'department_id',
        'team_name',
        'is_default',
        'is_active',
    ];

    protected function casts(): array
    {
        return [
            'is_overnight' => 'boolean',
            'is_flexible' => 'boolean',
            'grace_period_minutes' => 'integer',
            'half_day_hours_threshold' => 'float',
            'full_day_hours' => 'float',
            'is_default' => 'boolean',
            'is_active' => 'boolean',
        ];
    }

    public function department(): BelongsTo
    {
        return $this->belongsTo(Department::class);
    }
}
