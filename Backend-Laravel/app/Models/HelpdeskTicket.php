<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;
use Illuminate\Database\Eloquent\Relations\HasMany;

class HelpdeskTicket extends Model
{
    protected $fillable = [
        'ticket_number', 'employee_id', 'created_by_user_id', 'subject', 'description',
        'category', 'priority', 'status', 'assigned_to_employee_id', 'assigned_to_name',
        'attachment_document_ids', 'resolution_summary', 'created_at_utc', 'updated_at_utc',
        'resolved_at_utc', 'closed_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'attachment_document_ids' => 'array',
            'created_at_utc' => 'datetime',
            'updated_at_utc' => 'datetime',
            'resolved_at_utc' => 'datetime',
            'closed_at_utc' => 'datetime',
        ];
    }

    public function messages(): HasMany
    {
        return $this->hasMany(HelpdeskMessage::class, 'ticket_id');
    }

    public function employee(): BelongsTo
    {
        return $this->belongsTo(Employee::class);
    }

    public function creator(): BelongsTo
    {
        return $this->belongsTo(User::class, 'created_by_user_id');
    }
}
