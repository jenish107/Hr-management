<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class NotificationRecord extends Model
{
    protected $table = 'notifications';

    protected $fillable = [
        'recipient_user_id', 'title', 'message', 'type', 'category', 'module',
        'reference_id', 'link_url', 'is_read', 'read_at_utc', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'is_read' => 'boolean',
            'read_at_utc' => 'datetime',
            'created_at_utc' => 'datetime',
        ];
    }
}
