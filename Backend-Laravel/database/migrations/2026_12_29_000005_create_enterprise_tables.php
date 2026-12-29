<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('employee_goals', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('title', 120);
            $table->string('description', 300)->default('');
            $table->string('period', 40)->default('Q1 2026');
            $table->unsignedTinyInteger('progress_percent')->default(0);
            $table->string('status', 40)->default('InProgress');
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
        });

        Schema::create('performance_reviews', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('employee_name', 120)->default('');
            $table->string('cycle', 40)->default('Q1 2026');
            $table->text('self_assessment');
            $table->text('manager_feedback');
            $table->text('team_leader_feedback');
            $table->decimal('rating', 3, 1)->default(3);
            $table->string('status', 40)->default('Draft');
            $table->foreignId('reviewed_by_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
        });

        Schema::create('job_openings', function (Blueprint $table) {
            $table->id();
            $table->string('title', 120);
            $table->string('department_name', 120)->default('');
            $table->foreignId('department_id')->nullable()->constrained()->nullOnDelete();
            $table->string('location', 120)->default('Remote');
            $table->string('employment_type', 40)->default('FullTime');
            $table->unsignedSmallInteger('open_positions')->default(1);
            $table->text('description');
            $table->string('status', 40)->default('Open');
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
        });

        Schema::create('candidate_records', function (Blueprint $table) {
            $table->id();
            $table->foreignId('job_opening_id')->constrained('job_openings')->cascadeOnDelete();
            $table->string('full_name', 100);
            $table->string('email', 120)->index();
            $table->string('phone', 40)->default('');
            $table->string('resume_url', 500)->default('');
            $table->string('stage', 24)->default('Applied')->index();
            $table->text('notes');
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
        });

        Schema::create('interview_schedules', function (Blueprint $table) {
            $table->id();
            $table->foreignId('candidate_id')->constrained('candidate_records')->cascadeOnDelete();
            $table->string('interviewer_name', 120)->default('');
            $table->timestamp('scheduled_at_utc');
            $table->string('mode', 40)->default('Video');
            $table->text('feedback');
            $table->string('status', 40)->default('Scheduled');
            $table->timestamps();
        });

        Schema::create('training_programs', function (Blueprint $table) {
            $table->id();
            $table->string('title', 120);
            $table->string('category', 80)->default('Technical');
            $table->string('trainer_name', 120)->default('');
            $table->unsignedSmallInteger('duration_hours')->default(8);
            $table->date('start_date');
            $table->string('status', 40)->default('Active');
            $table->text('description');
            $table->timestamps();
        });

        Schema::create('training_enrollments', function (Blueprint $table) {
            $table->id();
            $table->foreignId('program_id')->constrained('training_programs')->cascadeOnDelete();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('employee_name', 120);
            $table->string('status', 40)->default('Enrolled');
            $table->unsignedTinyInteger('completion_percent')->default(0);
            $table->text('feedback');
            $table->string('certificate_url', 500)->nullable();
            $table->timestamp('enrolled_at_utc')->useCurrent();
            $table->timestamp('completed_at_utc')->nullable();
            $table->timestamps();
            $table->unique(['program_id', 'employee_id']);
        });

        Schema::create('company_assets', function (Blueprint $table) {
            $table->id();
            $table->string('name', 100);
            $table->string('category', 80)->default('Laptop');
            $table->string('serial_number', 60)->unique();
            $table->date('purchase_date');
            $table->decimal('purchase_price', 14, 2)->default(0);
            $table->date('warranty_until')->nullable();
            $table->string('status', 32)->default('Available');
            $table->foreignId('assigned_to_employee_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->string('assigned_to_name', 120)->nullable();
            $table->timestamps();
        });

        Schema::create('asset_assignments', function (Blueprint $table) {
            $table->id();
            $table->foreignId('asset_id')->constrained('company_assets')->cascadeOnDelete();
            $table->foreignId('employee_id')->constrained()->restrictOnDelete();
            $table->string('employee_name', 120);
            $table->timestamp('assigned_at_utc')->useCurrent();
            $table->timestamp('returned_at_utc')->nullable();
            $table->string('notes', 500)->default('');
            $table->timestamps();
            $table->index(['asset_id', 'returned_at_utc']);
        });

        Schema::create('expense_claims', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('employee_name', 120)->default('');
            $table->string('category', 80)->default('Travel');
            $table->decimal('amount', 14, 2);
            $table->string('currency', 8)->default('USD');
            $table->string('description', 300);
            $table->string('receipt_url', 500)->nullable();
            $table->string('status', 24)->default('Pending')->index();
            $table->unsignedBigInteger('approval_instance_id')->nullable();
            $table->foreignId('reviewed_by_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->string('reviewer_comment', 500)->nullable();
            $table->timestamp('reimbursed_at_utc')->nullable();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('expense_claims');
        Schema::dropIfExists('asset_assignments');
        Schema::dropIfExists('company_assets');
        Schema::dropIfExists('training_enrollments');
        Schema::dropIfExists('training_programs');
        Schema::dropIfExists('interview_schedules');
        Schema::dropIfExists('candidate_records');
        Schema::dropIfExists('job_openings');
        Schema::dropIfExists('performance_reviews');
        Schema::dropIfExists('employee_goals');
    }
};
