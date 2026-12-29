<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class AssetAssignment extends Model
{
    protected $fillable = [
        'asset_id', 'employee_id', 'employee_name', 'assigned_at_utc', 'returned_at_utc', 'notes',
    ];

    protected function casts(): array
    {
        return [
            'assigned_at_utc' => 'datetime',
            'returned_at_utc' => 'datetime',
        ];
    }
}
