<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('departments', function (Blueprint $table) {
            $table->id();
            $table->string('name', 120);
            $table->string('code', 32)->unique();
            $table->text('description')->nullable();
            $table->string('manager_name', 120)->nullable();
            $table->decimal('annual_budget', 14, 2)->default(0);
            $table->timestamps();
        });

        Schema::create('designations', function (Blueprint $table) {
            $table->id();
            $table->string('title', 120);
            $table->string('code', 32)->unique();
            $table->foreignId('department_id')->nullable()->constrained()->nullOnDelete();
            $table->unsignedSmallInteger('level')->default(1);
            $table->text('description')->nullable();
            $table->boolean('is_active')->default(true);
            $table->timestamps();
        });

        Schema::create('employees', function (Blueprint $table) {
            $table->id();
            $table->string('employee_code', 24)->unique();
            $table->string('first_name', 60);
            $table->string('last_name', 60);
            $table->string('email', 120)->unique();
            $table->string('personal_email', 120)->nullable();
            $table->string('phone', 32)->nullable();
            $table->date('date_of_birth')->nullable();
            $table->string('gender', 32)->nullable();
            $table->string('profile_image_url', 300)->nullable();
            $table->json('address')->nullable();
            $table->json('emergency_contacts')->nullable();
            $table->string('job_title', 80);
            $table->foreignId('department_id')->constrained()->restrictOnDelete();
            $table->foreignId('designation_id')->nullable()->constrained()->nullOnDelete();
            $table->string('team_name', 80)->nullable();
            $table->string('branch', 80)->default('Headquarters');
            $table->foreignId('manager_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->foreignId('team_leader_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->string('employment_type', 24)->default('FullTime');
            $table->string('location', 80)->default('Headquarters');
            $table->string('country', 80)->default('United States');
            $table->string('payroll_currency', 8)->default('USD');
            $table->date('hire_date');
            $table->date('probation_end_date')->nullable();
            $table->date('confirmation_date')->nullable();
            $table->date('resignation_date')->nullable();
            $table->date('termination_date')->nullable();
            $table->string('exit_reason', 300)->nullable();
            $table->decimal('salary', 14, 2)->default(0);
            $table->string('status', 24)->default('Active')->index();
            $table->timestamps();
            $table->index(['department_id', 'status']);
        });

        Schema::create('office_locations', function (Blueprint $table) {
            $table->id();
            $table->string('name', 100);
            $table->string('address', 240)->nullable();
            $table->double('latitude');
            $table->double('longitude');
            $table->unsignedInteger('geofence_radius_meters')->default(150);
            $table->unsignedInteger('max_accuracy_meters')->default(100);
            $table->boolean('allow_web_attendance')->default(true);
            $table->boolean('allow_gps_attendance')->default(true);
            $table->boolean('allow_remote_attendance')->default(true);
            $table->boolean('is_active')->default(true);
            $table->timestamps();
        });

        Schema::create('shifts', function (Blueprint $table) {
            $table->id();
            $table->string('name', 80);
            $table->string('code', 20)->unique();
            $table->string('start_time', 5)->default('09:00');
            $table->string('end_time', 5)->default('17:30');
            $table->boolean('is_overnight')->default(false);
            $table->boolean('is_flexible')->default(false);
            $table->unsignedSmallInteger('grace_period_minutes')->default(15);
            $table->decimal('half_day_hours_threshold', 4, 2)->default(4);
            $table->decimal('full_day_hours', 4, 2)->default(8);
            $table->foreignId('department_id')->nullable()->constrained()->nullOnDelete();
            $table->string('team_name', 80)->nullable();
            $table->boolean('is_default')->default(false);
            $table->boolean('is_active')->default(true);
            $table->timestamps();
        });

        Schema::create('attendance_records', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->date('date');
            $table->string('check_in_time', 40)->nullable();
            $table->string('check_out_time', 40)->nullable();
            $table->timestamp('check_in_utc')->nullable();
            $table->timestamp('check_out_utc')->nullable();
            $table->string('timezone', 64)->default('UTC');
            $table->string('method', 24)->default('Web');
            $table->foreignId('shift_id')->nullable()->constrained()->nullOnDelete();
            $table->string('shift_name', 80)->nullable();
            $table->json('breaks')->nullable();
            $table->unsignedInteger('total_break_minutes')->default(0);
            $table->unsignedInteger('worked_minutes')->default(0);
            $table->unsignedInteger('overtime_minutes')->default(0);
            $table->boolean('is_late')->default(false);
            $table->unsignedInteger('late_by_minutes')->default(0);
            $table->unsignedInteger('early_departure_minutes')->default(0);
            $table->json('check_in_location')->nullable();
            $table->json('check_out_location')->nullable();
            $table->string('status', 24)->default('Present');
            $table->string('notes', 200)->nullable();
            $table->timestamps();
            $table->unique(['employee_id', 'date']);
            $table->index(['date', 'status']);
        });

        Schema::create('attendance_corrections', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->foreignId('attendance_record_id')->nullable()->constrained()->nullOnDelete();
            $table->date('date');
            $table->string('requested_check_in_time', 40)->nullable();
            $table->string('requested_check_out_time', 40)->nullable();
            $table->string('requested_status', 24)->default('Present');
            $table->string('reason', 300);
            $table->string('supporting_document_url', 300)->nullable();
            $table->string('status', 24)->default('Pending')->index();
            $table->foreignId('reviewed_by_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->string('reviewed_by_name', 120)->nullable();
            $table->string('reviewer_comment', 240)->nullable();
            $table->timestamp('reviewed_at_utc')->nullable();
            $table->timestamps();
        });

        Schema::create('leave_types', function (Blueprint $table) {
            $table->id();
            $table->string('name', 60);
            $table->string('code', 20)->unique();
            $table->decimal('annual_quota_days', 6, 2)->default(12);
            $table->boolean('is_paid')->default(true);
            $table->boolean('allow_half_day')->default(true);
            $table->boolean('requires_document')->default(false);
            $table->unsignedSmallInteger('max_consecutive_days')->nullable();
            $table->boolean('is_active')->default(true);
            $table->timestamps();
        });

        Schema::create('leave_balances', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->foreignId('leave_type_id')->constrained()->cascadeOnDelete();
            $table->string('leave_type_code', 20);
            $table->string('leave_type_name', 60);
            $table->unsignedSmallInteger('year');
            $table->decimal('allocated_days', 6, 2)->default(0);
            $table->decimal('used_days', 6, 2)->default(0);
            $table->decimal('pending_days', 6, 2)->default(0);
            $table->timestamps();
            $table->unique(['employee_id', 'leave_type_id', 'year']);
        });

        Schema::create('holidays', function (Blueprint $table) {
            $table->id();
            $table->string('name', 100);
            $table->date('date')->index();
            $table->string('country', 80)->default('United States');
            $table->boolean('is_optional')->default(false);
            $table->string('description', 200)->nullable();
            $table->timestamps();
        });

        Schema::create('leave_requests', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('leave_type', 24)->default('Annual');
            $table->date('start_date');
            $table->date('end_date');
            $table->string('reason', 300);
            $table->string('status', 24)->default('Pending')->index();
            $table->foreignId('leave_type_id')->nullable()->constrained()->nullOnDelete();
            $table->boolean('is_half_day')->default(false);
            $table->string('half_day_session', 24)->nullable();
            $table->decimal('calculated_days', 6, 2)->nullable();
            $table->string('supporting_document_url', 300)->nullable();
            $table->unsignedBigInteger('approval_instance_id')->nullable();
            $table->timestamp('cancelled_at_utc')->nullable();
            $table->string('reviewed_by', 120)->nullable();
            $table->string('reviewer_note', 240)->nullable();
            $table->timestamps();
            $table->index(['employee_id', 'start_date', 'end_date']);
        });

        Schema::create('roles', function (Blueprint $table) {
            $table->id();
            $table->string('code', 40)->unique();
            $table->string('name', 80);
            $table->string('description', 240)->nullable();
            $table->unsignedSmallInteger('hierarchy_level')->default(0);
            $table->boolean('is_system')->default(true);
            $table->timestamps();
        });

        Schema::create('permissions', function (Blueprint $table) {
            $table->id();
            $table->string('key', 120)->unique();
            $table->string('module', 80);
            $table->string('description', 240)->nullable();
            $table->timestamps();
        });

        Schema::create('permission_role', function (Blueprint $table) {
            $table->foreignId('role_id')->constrained()->cascadeOnDelete();
            $table->foreignId('permission_id')->constrained()->cascadeOnDelete();
            $table->primary(['role_id', 'permission_id']);
        });

        Schema::create('refresh_tokens', function (Blueprint $table) {
            $table->id();
            $table->foreignId('user_id')->constrained()->cascadeOnDelete();
            $table->string('token_hash', 128)->unique();
            $table->string('family_id', 64)->index();
            $table->timestamp('expires_at_utc');
            $table->timestamp('revoked_at_utc')->nullable();
            $table->string('replaced_by_token_hash', 128)->nullable();
            $table->string('created_by_ip', 45)->nullable();
            $table->text('user_agent')->nullable();
            $table->timestamps();
        });

        Schema::create('otp_codes', function (Blueprint $table) {
            $table->string('email', 120)->primary();
            $table->string('otp_hash', 255);
            $table->string('role', 24);
            $table->unsignedSmallInteger('attempt_count')->default(0);
            $table->timestamp('expires_at_utc');
            $table->timestamps();
        });

        Schema::create('employee_history', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('event_type', 80);
            $table->text('summary');
            $table->longText('before_json')->nullable();
            $table->longText('after_json')->nullable();
            $table->foreignId('actor_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->string('actor_email', 120)->default('system');
            $table->timestamp('timestamp_utc')->useCurrent();
            $table->timestamps();
            $table->index(['employee_id', 'timestamp_utc']);
        });

        Schema::create('audit_logs', function (Blueprint $table) {
            $table->id();
            $table->foreignId('actor_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->string('actor_email', 120)->default('system');
            $table->string('actor_role', 40)->default('system');
            $table->string('action', 120);
            $table->string('module', 80);
            $table->string('entity_type', 80);
            $table->string('entity_id', 120)->nullable();
            $table->longText('before_json')->nullable();
            $table->longText('after_json')->nullable();
            $table->string('ip_address', 45)->nullable();
            $table->text('user_agent')->nullable();
            $table->text('notes')->nullable();
            $table->timestamp('timestamp_utc')->useCurrent()->index();
            $table->timestamps();
        });

        Schema::create('company_settings', function (Blueprint $table) {
            $table->unsignedInteger('id')->primary();
            $table->string('company_name', 120)->default('PeoplePulse HR');
            $table->string('legal_name', 160)->nullable();
            $table->string('logo_url', 300)->nullable();
            $table->string('contact_email', 120)->nullable();
            $table->string('contact_phone', 40)->nullable();
            $table->string('website', 200)->nullable();
            $table->string('address_line1', 160)->nullable();
            $table->string('address_line2', 160)->nullable();
            $table->string('city', 80)->nullable();
            $table->string('state', 80)->nullable();
            $table->string('country', 80)->default('United States');
            $table->string('postal_code', 24)->nullable();
            $table->string('default_timezone', 64)->default('UTC');
            $table->string('default_currency', 8)->default('USD');
            $table->json('working_days')->nullable();
            $table->json('attendance')->nullable();
            $table->json('payroll')->nullable();
            $table->foreignId('updated_by_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->timestamps();
        });

        Schema::table('users', function (Blueprint $table) {
            $table->foreign('employee_id')->references('id')->on('employees')->nullOnDelete();
            $table->foreign('department_id')->references('id')->on('departments')->nullOnDelete();
        });
    }

    public function down(): void
    {
        Schema::table('users', function (Blueprint $table) {
            $table->dropForeign(['employee_id']);
            $table->dropForeign(['department_id']);
        });

        Schema::dropIfExists('company_settings');
        Schema::dropIfExists('audit_logs');
        Schema::dropIfExists('employee_history');
        Schema::dropIfExists('otp_codes');
        Schema::dropIfExists('refresh_tokens');
        Schema::dropIfExists('permission_role');
        Schema::dropIfExists('permissions');
        Schema::dropIfExists('roles');
        Schema::dropIfExists('leave_requests');
        Schema::dropIfExists('holidays');
        Schema::dropIfExists('leave_balances');
        Schema::dropIfExists('leave_types');
        Schema::dropIfExists('attendance_corrections');
        Schema::dropIfExists('attendance_records');
        Schema::dropIfExists('shifts');
        Schema::dropIfExists('office_locations');
        Schema::dropIfExists('employees');
        Schema::dropIfExists('designations');
        Schema::dropIfExists('departments');
    }
};
