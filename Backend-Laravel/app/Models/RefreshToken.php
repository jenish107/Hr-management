<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\BelongsTo;

class RefreshToken extends Model
{
    protected $fillable = [
        'user_id',
        'token_hash',
        'family_id',
        'expires_at_utc',
        'revoked_at_utc',
        'replaced_by_token_hash',
        'created_by_ip',
        'user_agent',
    ];

    protected function casts(): array
    {
        return [
            'expires_at_utc' => 'datetime',
            'revoked_at_utc' => 'datetime',
        ];
    }

    public function user(): BelongsTo
    {
        return $this->belongsTo(User::class);
    }
}
