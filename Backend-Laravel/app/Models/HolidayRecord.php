<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class HolidayRecord extends Model
{
    protected $table = 'holidays';

    protected $fillable = [
        'name',
        'date',
        'country',
        'is_optional',
        'description',
    ];

    protected function casts(): array
    {
        return [
            'date' => 'date:Y-m-d',
            'is_optional' => 'boolean',
        ];
    }
}
