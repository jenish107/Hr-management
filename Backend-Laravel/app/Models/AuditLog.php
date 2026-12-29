<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class AuditLog extends Model
{
    protected $fillable = [
        'actor_user_id',
        'actor_email',
        'actor_role',
        'action',
        'module',
        'entity_type',
        'entity_id',
        'before_json',
        'after_json',
        'ip_address',
        'user_agent',
        'notes',
        'timestamp_utc',
    ];

    protected function casts(): array
    {
        return [
            'timestamp_utc' => 'datetime',
        ];
    }
}
