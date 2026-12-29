<?php

namespace Tests\Feature;

use App\Mail\OtpVerificationMail;
use App\Models\OtpCode;
use App\Models\RefreshToken;
use App\Models\User;
use Database\Seeders\HrDefaultsSeeder;
use Illuminate\Foundation\Testing\RefreshDatabase;
use Illuminate\Support\Facades\Mail;
use Tests\TestCase;

class AuthApiTest extends TestCase
{
    use RefreshDatabase;

    public function test_signup_rejects_client_supplied_privileges(): void
    {
        $response = $this->postJson('/api/auth/signup', [
            'fullName' => 'New Employee',
            'email' => 'new@example.com',
            'password' => 'StrongPassword123!',
            'role' => 'HR',
        ]);

        $response->assertBadRequest()
            ->assertJsonPath('code', 'FORBIDDEN_SIGNUP_FIELD');

        $this->assertDatabaseMissing('users', ['email' => 'new@example.com']);
    }

    public function test_otp_verification_issues_and_rotates_tokens(): void
    {
        Mail::fake();
        $this->seed(HrDefaultsSeeder::class);

        $signup = $this->postJson('/api/auth/signup', [
            'fullName' => 'New Employee',
            'email' => 'new@example.com',
            'password' => 'StrongPassword123!',
        ]);

        $signup->assertOk()
            ->assertJsonPath('requiresOtp', true)
            ->assertJsonPath('role', 'Employee');
        $this->assertDatabaseHas('users', ['email' => 'new@example.com', 'role' => 'Employee', 'is_verified' => false]);
        $this->assertDatabaseHas('otp_codes', ['email' => 'new@example.com']);

        $otpCode = null;
        Mail::assertSent(OtpVerificationMail::class, function (OtpVerificationMail $mail) use (&$otpCode): bool {
            $otpCode = $mail->otpCode;

            return $mail->hasTo('new@example.com');
        });
        $this->assertNotNull($otpCode);

        $verified = $this->postJson('/api/auth/verify-otp', [
            'email' => 'new@example.com',
            'otp' => $otpCode,
        ]);
        $verified->assertOk()
            ->assertJsonStructure([
                'token',
                'refreshToken',
                'accessTokenExpiresAtUtc',
                'refreshTokenExpiresAtUtc',
                'user' => ['id', 'fullName', 'email', 'role', 'permissions'],
            ]);

        $oldRefreshToken = $verified->json('refreshToken');
        $rotated = $this->postJson('/api/auth/refresh', ['refreshToken' => $oldRefreshToken]);
        $rotated->assertOk()->assertJsonPath('user.email', 'new@example.com');
        $this->assertNotSame($oldRefreshToken, $rotated->json('refreshToken'));

        $reused = $this->postJson('/api/auth/refresh', ['refreshToken' => $oldRefreshToken]);
        $reused->assertUnauthorized()->assertJsonPath('code', 'REFRESH_TOKEN_REUSED');
        $this->assertSame(2, RefreshToken::query()->count());
        $this->assertNull(RefreshToken::query()->whereNull('revoked_at_utc')->first());
        $this->assertNull(OtpCode::query()->find('new@example.com'));
        $this->assertDatabaseHas('users', ['email' => 'new@example.com', 'is_verified' => true]);
    }

    public function test_me_requires_a_valid_sanctum_bearer_token(): void
    {
        $this->getJson('/api/auth/me')->assertUnauthorized();

        $this->seed(HrDefaultsSeeder::class);
        $user = User::query()->create([
            'full_name' => 'HR Admin',
            'email' => 'hr@example.com',
            'password' => 'StrongPassword123!',
            'role' => 'HR',
            'is_verified' => true,
            'is_active' => true,
        ]);
        $token = $user->createToken('test-token')->plainTextToken;

        $this->withToken($token)->getJson('/api/auth/me')
            ->assertOk()
            ->assertJsonPath('fullName', 'HR Admin')
            ->assertJsonPath('role', 'HR');
    }
}
