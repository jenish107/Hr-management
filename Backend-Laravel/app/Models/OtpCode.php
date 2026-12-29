<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class OtpCode extends Model
{
    protected $primaryKey = 'email';

    public $incrementing = false;

    protected $keyType = 'string';

    protected $fillable = [
        'email',
        'otp_hash',
        'role',
        'attempt_count',
        'expires_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'attempt_count' => 'integer',
            'expires_at_utc' => 'datetime',
        ];
    }
}
