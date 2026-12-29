<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class CompanyAsset extends Model
{
    protected $fillable = [
        'name', 'category', 'serial_number', 'purchase_date', 'purchase_price', 'warranty_until',
        'status', 'assigned_to_employee_id', 'assigned_to_name',
    ];

    protected function casts(): array
    {
        return [
            'purchase_date' => 'date:Y-m-d',
            'purchase_price' => 'float',
            'warranty_until' => 'date:Y-m-d',
        ];
    }
}
