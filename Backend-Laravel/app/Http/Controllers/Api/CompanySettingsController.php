<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\CompanySettings;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

class CompanySettingsController extends Controller
{
    private const DEFAULT_ATTENDANCE = [
        'allowWebAttendance' => true,
        'allowGpsAttendance' => true,
        'requireGpsForOfficeStaff' => false,
        'defaultGeofenceRadiusMeters' => 150,
        'workStartTime' => '09:00',
        'workEndTime' => '17:30',
        'gracePeriodMinutes' => 15,
        'halfDayHoursThreshold' => 4,
    ];

    private const DEFAULT_PAYROLL = [
        'defaultPayFrequency' => 'Monthly',
        'payDayOfMonth' => 28,
        'overtimeMultiplier' => 1.5,
        'taxYearStartMonth' => 1,
    ];

    public function publicProfile(): JsonResponse
    {
        $settings = $this->settings();

        return response()->json([
            'companyName' => $settings->company_name,
            'logoUrl' => $settings->logo_url ?? '',
            'defaultTimezone' => $settings->default_timezone,
            'defaultCurrency' => $settings->default_currency,
            'workingDays' => $settings->working_days ?? ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'],
            'attendance' => $settings->attendance ?? self::DEFAULT_ATTENDANCE,
        ]);
    }

    public function show(): JsonResponse
    {
        return response()->json($this->toApi($this->settings()));
    }

    public function update(Request $request): JsonResponse
    {
        $weekdays = ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday', 'Sunday'];
        $validated = $request->validate([
            'companyName' => ['required', 'string', 'max:120'],
            'legalName' => ['sometimes', 'nullable', 'string', 'max:160'],
            'logoUrl' => ['sometimes', 'nullable', 'string', 'max:300'],
            'contactEmail' => ['sometimes', 'nullable', 'email', 'max:120'],
            'contactPhone' => ['sometimes', 'nullable', 'string', 'max:40'],
            'website' => ['sometimes', 'nullable', 'string', 'max:200'],
            'addressLine1' => ['sometimes', 'nullable', 'string', 'max:160'],
            'addressLine2' => ['sometimes', 'nullable', 'string', 'max:160'],
            'city' => ['sometimes', 'nullable', 'string', 'max:80'],
            'state' => ['sometimes', 'nullable', 'string', 'max:80'],
            'country' => ['sometimes', 'nullable', 'string', 'max:80'],
            'postalCode' => ['sometimes', 'nullable', 'string', 'max:24'],
            'defaultTimezone' => ['required', 'string', 'max:64'],
            'defaultCurrency' => ['required', 'string', 'max:8'],
            'workingDays' => ['sometimes', 'array', 'max:7'],
            'workingDays.*' => ['string', 'in:'.implode(',', $weekdays)],
            'attendance' => ['sometimes', 'array'],
            'attendance.allowWebAttendance' => ['sometimes', 'boolean'],
            'attendance.allowGpsAttendance' => ['sometimes', 'boolean'],
            'attendance.requireGpsForOfficeStaff' => ['sometimes', 'boolean'],
            'attendance.defaultGeofenceRadiusMeters' => ['sometimes', 'integer', 'min:10', 'max:5000'],
            'attendance.workStartTime' => ['sometimes', 'string', 'date_format:H:i'],
            'attendance.workEndTime' => ['sometimes', 'string', 'date_format:H:i'],
            'attendance.gracePeriodMinutes' => ['sometimes', 'integer', 'min:0', 'max:120'],
            'attendance.halfDayHoursThreshold' => ['sometimes', 'numeric', 'min:1', 'max:12'],
            'payroll' => ['sometimes', 'array'],
            'payroll.defaultPayFrequency' => ['sometimes', 'string', 'max:40'],
            'payroll.payDayOfMonth' => ['sometimes', 'integer', 'min:1', 'max:28'],
            'payroll.overtimeMultiplier' => ['sometimes', 'numeric', 'min:1', 'max:4'],
            'payroll.taxYearStartMonth' => ['sometimes', 'integer', 'min:1', 'max:12'],
        ]);

        $settings = $this->settings();
        $before = $this->toApi($settings);
        $attendance = array_merge(self::DEFAULT_ATTENDANCE, $validated['attendance'] ?? []);
        $payroll = array_merge(self::DEFAULT_PAYROLL, $validated['payroll'] ?? []);
        $settings->update([
            'company_name' => trim($validated['companyName']),
            'legal_name' => $validated['legalName'] ?? '',
            'logo_url' => $validated['logoUrl'] ?? '',
            'contact_email' => $validated['contactEmail'] ?? '',
            'contact_phone' => $validated['contactPhone'] ?? '',
            'website' => $validated['website'] ?? '',
            'address_line1' => $validated['addressLine1'] ?? '',
            'address_line2' => $validated['addressLine2'] ?? '',
            'city' => $validated['city'] ?? '',
            'state' => $validated['state'] ?? '',
            'country' => $validated['country'] ?? 'United States',
            'postal_code' => $validated['postalCode'] ?? '',
            'default_timezone' => $validated['defaultTimezone'],
            'default_currency' => strtoupper($validated['defaultCurrency']),
            'working_days' => $validated['workingDays'] ?? ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'],
            'attendance' => $attendance,
            'payroll' => $payroll,
            'updated_by_user_id' => $request->user()->id,
        ]);
        $settings->refresh();
        $after = $this->toApi($settings);
        AuditLog::query()->create([
            'actor_user_id' => $request->user()->id,
            'actor_email' => $request->user()->email,
            'actor_role' => $request->user()->role,
            'action' => 'settings.company_updated',
            'module' => 'Settings',
            'entity_type' => 'CompanySettings',
            'entity_id' => '1',
            'before_json' => json_encode($before, JSON_THROW_ON_ERROR),
            'after_json' => json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'notes' => 'Updated global company settings.',
            'timestamp_utc' => now(),
        ]);

        return response()->json($after);
    }

    private function settings(): CompanySettings
    {
        return CompanySettings::query()->firstOrCreate(
            ['id' => 1],
            [
                'company_name' => 'PeoplePulse HR',
                'country' => 'United States',
                'default_timezone' => 'UTC',
                'default_currency' => 'USD',
                'working_days' => ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'],
                'attendance' => self::DEFAULT_ATTENDANCE,
                'payroll' => self::DEFAULT_PAYROLL,
            ],
        );
    }

    private function toApi(CompanySettings $settings): array
    {
        return [
            'id' => $settings->id,
            'companyName' => $settings->company_name,
            'legalName' => $settings->legal_name ?? '',
            'logoUrl' => $settings->logo_url ?? '',
            'contactEmail' => $settings->contact_email ?? '',
            'contactPhone' => $settings->contact_phone ?? '',
            'website' => $settings->website ?? '',
            'addressLine1' => $settings->address_line1 ?? '',
            'addressLine2' => $settings->address_line2 ?? '',
            'city' => $settings->city ?? '',
            'state' => $settings->state ?? '',
            'country' => $settings->country ?? 'United States',
            'postalCode' => $settings->postal_code ?? '',
            'defaultTimezone' => $settings->default_timezone,
            'defaultCurrency' => $settings->default_currency,
            'workingDays' => $settings->working_days ?? ['Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday'],
            'attendance' => array_merge(self::DEFAULT_ATTENDANCE, $settings->attendance ?? []),
            'payroll' => array_merge(self::DEFAULT_PAYROLL, $settings->payroll ?? []),
            'updatedAtUtc' => $settings->updated_at?->toISOString(),
            'updatedByUserId' => $settings->updated_by_user_id,
        ];
    }
}
