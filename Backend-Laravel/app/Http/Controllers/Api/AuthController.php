<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Mail\OtpVerificationMail;
use App\Models\AuditLog;
use App\Models\Employee;
use App\Models\OtpCode;
use App\Models\RefreshToken;
use App\Models\Role;
use App\Models\User;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Hash;
use Illuminate\Support\Facades\Mail;
use Illuminate\Support\Str;
use Symfony\Component\Mailer\Exception\TransportExceptionInterface;

class AuthController extends Controller
{
    private const MAX_OTP_ATTEMPTS = 5;

    public function signup(Request $request): JsonResponse
    {
        $blockedFields = ['role', 'roleid', 'permissions', 'permission', 'isactive', 'isverified'];
        $blocked = collect(array_keys($request->all()))
            ->first(fn (string $field): bool => in_array(strtolower($field), $blockedFields, true));

        if ($blocked !== null) {
            $this->audit(null, $request, 'Anonymous', 'auth.signup.rejected_privilege_field', 'User', null, [
                'field' => $blocked,
            ], 'Blocked public signup attempt containing restricted role/permission field.');

            return response()->json([
                'code' => 'FORBIDDEN_SIGNUP_FIELD',
                'message' => "Field '{$blocked}' is not allowed during public registration. All public accounts are assigned the Employee role.",
            ], 400);
        }

        $validated = $request->validate([
            'fullName' => ['required', 'string', 'max:80'],
            'email' => ['required', 'email', 'max:120'],
            'password' => ['required', 'string', 'min:8', 'max:100'],
        ]);

        $email = Str::lower(trim($validated['email']));
        if (User::query()->where('email', $email)->exists()) {
            return response()->json([
                'code' => 'USER_EXISTS',
                'message' => 'An account with this email already exists. Please sign in instead.',
            ], 409);
        }

        $employee = Employee::query()->where('email', $email)->first();
        $user = User::query()->create([
            'full_name' => trim($validated['fullName']),
            'email' => $email,
            'password' => Hash::make($validated['password']),
            'role' => 'Employee',
            'is_verified' => false,
            'is_active' => true,
            'employee_id' => $employee?->id,
            'department_id' => $employee?->department_id,
        ]);

        $this->audit($user, $request, $user->role, 'auth.signup', 'User', (string) $user->id, [
            'id' => $user->id,
            'fullName' => $user->full_name,
            'email' => $user->email,
            'role' => $user->role,
        ], 'Public user registered with Employee role.');

        return $this->issueOtp($user, 'Verification OTP sent to %s via Gmail SMTP.');
    }

    public function login(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'email' => ['required', 'email', 'max:120'],
            'password' => ['required', 'string'],
            'role' => ['sometimes', 'nullable', 'string', 'max:24'],
        ]);

        $email = Str::lower(trim($validated['email']));
        $user = User::query()->where('email', $email)->first();

        if ($user === null) {
            $this->audit(null, $request, 'Anonymous', 'auth.login.failed', 'User', null, null, 'Account not found.');

            return response()->json([
                'code' => 'USER_NOT_FOUND',
                'message' => 'No account found with this email in the database. Please sign up first.',
            ], 404);
        }

        if (! $user->is_active) {
            $this->audit($user, $request, $user->role, 'auth.login.blocked_inactive', 'User', (string) $user->id, null, 'Inactive account attempted login.');

            return response()->json([
                'code' => 'ACCOUNT_DEACTIVATED',
                'message' => 'This account has been deactivated. Contact an administrator.',
            ], 403);
        }

        if ($user->lockout_until_utc?->isFuture()) {
            $minutesLeft = max(1, (int) ceil(now()->diffInSeconds($user->lockout_until_utc) / 60));

            return response()->json([
                'code' => 'ACCOUNT_LOCKED',
                'message' => "Account temporarily locked due to repeated failed attempts. Try again in {$minutesLeft} minute(s).",
            ], 429);
        }

        if (isset($validated['role']) && $validated['role'] !== null && strcasecmp($validated['role'], $user->role) !== 0) {
            return response()->json([
                'code' => 'ROLE_MISMATCH',
                'message' => "This email is registered as {$this->roleDisplayName($user->role)}. Select the correct role to sign in.",
            ], 400);
        }

        if (! Hash::check($validated['password'], $user->password)) {
            $attempts = $user->failed_login_attempts + 1;
            $user->forceFill([
                'failed_login_attempts' => $attempts,
                'lockout_until_utc' => $attempts >= 5 ? now()->addMinutes(15) : $user->lockout_until_utc,
            ])->save();
            $this->audit($user, $request, $user->role, 'auth.login.failed', 'User', (string) $user->id, null, 'Invalid password.');

            return response()->json([
                'code' => 'INVALID_CREDENTIALS',
                'message' => 'Incorrect email or password.',
            ], 401);
        }

        $user->forceFill([
            'failed_login_attempts' => 0,
            'lockout_until_utc' => null,
        ])->save();

        return $this->issueOtp($user, 'A 6-digit OTP has been sent to %s.');
    }

    public function verifyOtp(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'email' => ['required', 'email', 'max:120'],
            'otp' => ['required', 'string', 'size:6'],
            'role' => ['sometimes', 'nullable', 'string', 'max:24'],
        ]);

        $email = Str::lower(trim($validated['email']));
        $user = User::query()->where('email', $email)->first();
        if ($user === null) {
            return response()->json(['code' => 'USER_NOT_FOUND', 'message' => 'User not found.'], 404);
        }
        if (! $user->is_active) {
            return response()->json(['code' => 'ACCOUNT_DEACTIVATED', 'message' => 'This account has been deactivated.'], 403);
        }

        $otp = OtpCode::query()->whereKey($email)->first();
        if ($otp === null || $otp->expires_at_utc->isPast()) {
            return response()->json(['code' => 'OTP_EXPIRED', 'message' => 'OTP has expired. Please request a new code.'], 400);
        }
        if ($otp->attempt_count >= self::MAX_OTP_ATTEMPTS) {
            $otp->delete();

            return response()->json([
                'code' => 'OTP_MAX_ATTEMPTS',
                'message' => 'Too many invalid OTP attempts. Please request a new verification code.',
            ], 429);
        }

        if (! Hash::check(trim($validated['otp']), $otp->otp_hash)) {
            $otp->increment('attempt_count');
            if ($otp->fresh()->attempt_count >= self::MAX_OTP_ATTEMPTS) {
                $otp->delete();

                return response()->json([
                    'code' => 'OTP_MAX_ATTEMPTS',
                    'message' => 'Too many invalid OTP attempts. Please request a new verification code.',
                ], 429);
            }

            return response()->json([
                'code' => 'INVALID_OTP',
                'message' => 'Invalid OTP code. Please check your email and try again.',
            ], 401);
        }

        $user->forceFill([
            'is_verified' => true,
            'last_login_at_utc' => now(),
            'failed_login_attempts' => 0,
            'lockout_until_utc' => null,
        ])->save();
        $otp->delete();

        $session = $this->createSession($user, $request);
        $this->audit($user, $request, $user->role, 'auth.login.success', 'User', (string) $user->id, null, 'User verified OTP and started session.');

        return response()->json($session);
    }

    public function refresh(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'refreshToken' => ['required', 'string'],
        ]);
        $tokenHash = strtoupper(hash('sha256', trim($validated['refreshToken'])));

        $result = DB::transaction(function () use ($tokenHash, $request): array {
            $record = RefreshToken::query()->where('token_hash', $tokenHash)->lockForUpdate()->first();
            if ($record === null) {
                return ['error' => 'INVALID_REFRESH_TOKEN', 'message' => 'Refresh token is invalid.', 'status' => 401];
            }

            if ($record->revoked_at_utc !== null) {
                RefreshToken::query()->where('family_id', $record->family_id)->whereNull('revoked_at_utc')->update([
                    'revoked_at_utc' => now(),
                    'updated_at' => now(),
                ]);

                return ['error' => 'REFRESH_TOKEN_REUSED', 'message' => 'Session revoked for security. Please sign in again.', 'status' => 401, 'user_id' => $record->user_id, 'family_id' => $record->family_id];
            }

            if ($record->expires_at_utc->isPast()) {
                $record->update(['revoked_at_utc' => now()]);

                return ['error' => 'REFRESH_TOKEN_EXPIRED', 'message' => 'Refresh token expired. Please sign in again.', 'status' => 401];
            }

            $user = User::query()->find($record->user_id);
            if ($user === null || ! $user->is_active) {
                RefreshToken::query()->where('family_id', $record->family_id)->whereNull('revoked_at_utc')->update([
                    'revoked_at_utc' => now(),
                    'updated_at' => now(),
                ]);

                return ['error' => 'ACCOUNT_DEACTIVATED', 'message' => 'Account is inactive. Please contact an administrator.', 'status' => 401];
            }

            $rawRefreshToken = rtrim(strtr(base64_encode(random_bytes(64)), '+/', '-_'), '=');
            $newRefreshHash = strtoupper(hash('sha256', $rawRefreshToken));
            $refreshExpiresAt = now()->addDays(14);
            $record->update([
                'revoked_at_utc' => now(),
                'replaced_by_token_hash' => $newRefreshHash,
            ]);
            RefreshToken::query()->create([
                'user_id' => $user->id,
                'token_hash' => $newRefreshHash,
                'family_id' => $record->family_id,
                'expires_at_utc' => $refreshExpiresAt,
                'created_by_ip' => $request->ip(),
                'user_agent' => $request->userAgent(),
            ]);

            return ['session' => $this->createSession($user, $request, $rawRefreshToken, $refreshExpiresAt)];
        });

        if (isset($result['error'])) {
            if ($result['error'] === 'REFRESH_TOKEN_REUSED') {
                $this->audit(null, $request, 'unknown', 'auth.token.reuse_detected', 'RefreshToken', null, [
                    'familyId' => $result['family_id'],
                ], 'Revoked refresh token reused; entire token family revoked.');
            }

            return response()->json([
                'code' => $result['error'],
                'message' => $result['message'],
            ], $result['status']);
        }

        return response()->json($result['session']);
    }

    public function logout(Request $request): JsonResponse
    {
        /** @var User $user */
        $user = $request->user();
        $validated = $request->validate([
            'refreshToken' => ['sometimes', 'nullable', 'string'],
            'revokeAllSessions' => ['sometimes', 'boolean'],
        ]);

        if (($validated['revokeAllSessions'] ?? false) === true) {
            RefreshToken::query()->where('user_id', $user->id)->whereNull('revoked_at_utc')->update([
                'revoked_at_utc' => now(),
                'updated_at' => now(),
            ]);
        } elseif (! empty($validated['refreshToken'])) {
            RefreshToken::query()->where('token_hash', strtoupper(hash('sha256', trim($validated['refreshToken']))))
                ->where('user_id', $user->id)
                ->whereNull('revoked_at_utc')
                ->update(['revoked_at_utc' => now(), 'updated_at' => now()]);
        }

        $user->currentAccessToken()?->delete();
        $this->audit($user, $request, $user->role, 'auth.logout', 'User', (string) $user->id, [
            'revokeAll' => ($validated['revokeAllSessions'] ?? false) === true,
        ], 'User logged out.');

        return response()->json(['message' => 'Signed out successfully.']);
    }

    public function resendOtp(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'email' => ['required', 'email', 'max:120'],
            'role' => ['sometimes', 'nullable', 'string', 'max:24'],
        ]);

        $user = User::query()->where('email', Str::lower(trim($validated['email'])))->first();
        if ($user === null) {
            return response()->json(['code' => 'USER_NOT_FOUND', 'message' => 'No account found with this email.'], 404);
        }
        if (! $user->is_active) {
            return response()->json(['code' => 'ACCOUNT_DEACTIVATED', 'message' => 'This account has been deactivated.'], 403);
        }

        return $this->issueOtp($user, 'A new 6-digit OTP was sent to %s.');
    }

    public function me(Request $request): JsonResponse
    {
        /** @var User $user */
        $user = $request->user();
        if (! $user->is_active) {
            return response()->json(['message' => 'Unauthenticated.'], 401);
        }

        return response()->json($this->userProfile($user));
    }

    private function issueOtp(User $user, string $message): JsonResponse
    {
        $otpCode = (string) random_int(100000, 999999);
        OtpCode::query()->updateOrCreate(
            ['email' => $user->email],
            [
                'otp_hash' => Hash::make($otpCode),
                'role' => $user->role,
                'attempt_count' => 0,
                'expires_at_utc' => now()->addMinutes(10),
            ],
        );

        try {
            Mail::to($user->email)->send(new OtpVerificationMail($user->full_name, $otpCode, $user->role));
        } catch (TransportExceptionInterface $exception) {
            report($exception);

            return response()->json([
                'code' => 'SMTP_ERROR',
                'message' => 'Unable to send verification email right now. Please try again later.',
            ], 500);
        }

        return response()->json([
            'requiresOtp' => true,
            'email' => $user->email,
            'role' => $user->role,
            'message' => sprintf($message, $user->email),
        ]);
    }

    private function createSession(User $user, Request $request, ?string $rawRefreshToken = null, mixed $refreshExpiresAt = null): array
    {
        $accessExpiresAt = now()->addMinutes((int) config('sanctum.expiration', 60));
        $accessToken = $user->createToken('peoplepulse-access', ['*'], $accessExpiresAt)->plainTextToken;

        if ($rawRefreshToken === null) {
            $rawRefreshToken = rtrim(strtr(base64_encode(random_bytes(64)), '+/', '-_'), '=');
            $refreshExpiresAt = now()->addDays(14);
            RefreshToken::query()->create([
                'user_id' => $user->id,
                'token_hash' => strtoupper(hash('sha256', $rawRefreshToken)),
                'family_id' => (string) Str::uuid(),
                'expires_at_utc' => $refreshExpiresAt,
                'created_by_ip' => $request->ip(),
                'user_agent' => $request->userAgent(),
            ]);
        }

        return [
            'token' => $accessToken,
            'refreshToken' => $rawRefreshToken,
            'accessTokenExpiresAtUtc' => $accessExpiresAt->toISOString(),
            'refreshTokenExpiresAtUtc' => $refreshExpiresAt->toISOString(),
            'user' => $this->userProfile($user),
        ];
    }

    private function userProfile(User $user): array
    {
        $role = Role::query()->with('permissions')->where('code', $user->role)->first();
        $permissions = $user->role === 'SuperAdmin'
            ? \App\Models\Permission::query()->orderBy('key')->pluck('key')->all()
            : ($role?->permissions->pluck('key')->all() ?? []);

        return [
            'id' => $user->id,
            'fullName' => $user->full_name,
            'email' => $user->email,
            'role' => $user->role,
            'roleDisplayName' => $role?->name ?? $user->role,
            'employeeId' => $user->employee_id,
            'departmentId' => $user->department_id,
            'isActive' => $user->is_active,
            'permissions' => $permissions,
        ];
    }

    private function roleDisplayName(string $role): string
    {
        return Role::query()->where('code', $role)->value('name') ?? $role;
    }

    private function audit(?User $user, Request $request, string $role, string $action, string $entityType, ?string $entityId, mixed $after = null, ?string $notes = null): void
    {
        AuditLog::query()->create([
            'actor_user_id' => $user?->id,
            'actor_email' => $user?->email ?? (string) $request->input('email', 'system'),
            'actor_role' => $role,
            'action' => $action,
            'module' => 'Auth',
            'entity_type' => $entityType,
            'entity_id' => $entityId,
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'notes' => $notes,
            'timestamp_utc' => now(),
        ]);
    }
}
