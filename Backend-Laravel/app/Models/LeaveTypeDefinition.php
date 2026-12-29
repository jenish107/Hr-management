<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class LeaveTypeDefinition extends Model
{
    protected $table = 'leave_types';

    protected $fillable = [
        'name',
        'code',
        'annual_quota_days',
        'is_paid',
        'allow_half_day',
        'requires_document',
        'max_consecutive_days',
        'is_active',
    ];

    protected function casts(): array
    {
        return [
            'annual_quota_days' => 'float',
            'is_paid' => 'boolean',
            'allow_half_day' => 'boolean',
            'requires_document' => 'boolean',
            'max_consecutive_days' => 'integer',
            'is_active' => 'boolean',
        ];
    }
}
