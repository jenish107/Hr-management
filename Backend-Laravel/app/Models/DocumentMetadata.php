<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class DocumentMetadata extends Model
{
    protected $table = 'documents';

    protected $fillable = [
        'employee_id', 'title', 'category', 'original_file_name', 'stored_file_name',
        'content_type', 'size_bytes', 'sha256_checksum', 'expiry_date', 'is_verified',
        'uploaded_by_user_id', 'uploaded_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'expiry_date' => 'date:Y-m-d',
            'is_verified' => 'boolean',
            'uploaded_at_utc' => 'datetime',
        ];
    }
}
