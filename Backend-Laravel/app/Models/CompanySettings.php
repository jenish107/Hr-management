<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class CompanySettings extends Model
{
    protected $table = 'company_settings';

    public $incrementing = false;

    protected $fillable = [
        'company_name',
        'legal_name',
        'logo_url',
        'contact_email',
        'contact_phone',
        'website',
        'address_line1',
        'address_line2',
        'city',
        'state',
        'country',
        'postal_code',
        'default_timezone',
        'default_currency',
        'working_days',
        'attendance',
        'payroll',
        'updated_by_user_id',
    ];

    protected function casts(): array
    {
        return [
            'working_days' => 'array',
            'attendance' => 'array',
            'payroll' => 'array',
            'updated_by_user_id' => 'integer',
        ];
    }
}
