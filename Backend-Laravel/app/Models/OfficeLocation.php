<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class OfficeLocation extends Model
{
    protected $fillable = [
        'name',
        'address',
        'latitude',
        'longitude',
        'geofence_radius_meters',
        'max_accuracy_meters',
        'allow_web_attendance',
        'allow_gps_attendance',
        'allow_remote_attendance',
        'is_active',
    ];

    protected function casts(): array
    {
        return [
            'latitude' => 'float',
            'longitude' => 'float',
            'geofence_radius_meters' => 'integer',
            'max_accuracy_meters' => 'integer',
            'allow_web_attendance' => 'boolean',
            'allow_gps_attendance' => 'boolean',
            'allow_remote_attendance' => 'boolean',
            'is_active' => 'boolean',
        ];
    }
}
