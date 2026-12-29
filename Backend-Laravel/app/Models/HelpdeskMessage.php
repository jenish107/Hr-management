<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class HelpdeskMessage extends Model
{
    protected $fillable = [
        'ticket_id', 'sender_user_id', 'sender_name', 'sender_role', 'message',
        'attachment_document_ids', 'is_internal_note', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'attachment_document_ids' => 'array',
            'is_internal_note' => 'boolean',
            'created_at_utc' => 'datetime',
        ];
    }
}
