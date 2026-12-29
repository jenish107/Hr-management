<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('onboarding_records', function (Blueprint $table) {
            $table->id();
            $table->string('first_name', 60);
            $table->string('last_name', 60);
            $table->string('email', 120)->index();
            $table->string('personal_email', 120)->default('');
            $table->string('phone', 32)->default('');
            $table->date('date_of_birth')->nullable();
            $table->string('job_title', 80);
            $table->foreignId('department_id')->constrained()->restrictOnDelete();
            $table->foreignId('designation_id')->nullable()->constrained()->nullOnDelete();
            $table->foreignId('manager_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->string('employment_type', 24)->default('FullTime');
            $table->string('location', 80)->default('Headquarters');
            $table->string('country', 80)->default('United States');
            $table->string('payroll_currency', 8)->default('USD');
            $table->date('joining_date');
            $table->decimal('offered_salary', 14, 2)->default(0);
            $table->string('status', 24)->default('Draft')->index();
            $table->unsignedTinyInteger('completion_percent')->default(0);
            $table->unsignedBigInteger('approval_instance_id')->nullable();
            $table->foreignId('created_employee_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->json('document_ids');
            $table->string('notes', 500)->default('');
            $table->string('rejection_reason', 300)->nullable();
            $table->foreignId('created_by_user_id')->constrained('users')->restrictOnDelete();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamp('updated_at_utc')->useCurrent();
            $table->timestamp('approved_at_utc')->nullable();
            $table->timestamp('completed_at_utc')->nullable();
            $table->timestamps();
            $table->index(['status', 'joining_date']);
            $table->index('manager_id');
        });

        Schema::create('onboarding_tasks', function (Blueprint $table) {
            $table->id();
            $table->foreignId('onboarding_id')->constrained('onboarding_records')->cascadeOnDelete();
            $table->string('title', 120);
            $table->string('description', 300)->default('');
            $table->string('category', 24)->default('HR');
            $table->foreignId('assigned_to_employee_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->string('assigned_to_name', 120)->nullable();
            $table->date('due_date')->nullable();
            $table->string('status', 24)->default('Pending');
            $table->boolean('is_required')->default(true);
            $table->foreignId('linked_document_id')->nullable()->constrained('documents')->nullOnDelete();
            $table->timestamp('completed_at_utc')->nullable();
            $table->foreignId('completed_by_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
            $table->index(['onboarding_id', 'status']);
        });

        Schema::create('offboarding_records', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->restrictOnDelete();
            $table->string('type', 24)->default('Resignation');
            $table->date('resignation_date');
            $table->date('last_working_day');
            $table->unsignedSmallInteger('notice_period_days')->default(30);
            $table->string('reason', 500);
            $table->string('notes', 500)->default('');
            $table->string('status', 24)->default('Draft')->index();
            $table->unsignedTinyInteger('clearance_percent')->default(0);
            $table->string('settlement_status', 24)->default('Pending');
            $table->decimal('final_settlement_amount', 14, 2)->default(0);
            $table->boolean('account_deactivated')->default(false);
            $table->timestamp('account_deactivated_at_utc')->nullable();
            $table->unsignedBigInteger('approval_instance_id')->nullable();
            $table->json('exit_interview')->nullable();
            $table->string('rejection_reason', 300)->nullable();
            $table->foreignId('created_by_user_id')->constrained('users')->restrictOnDelete();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamp('updated_at_utc')->useCurrent();
            $table->timestamp('approved_at_utc')->nullable();
            $table->timestamp('completed_at_utc')->nullable();
            $table->timestamps();
            $table->index(['employee_id', 'status']);
            $table->index('last_working_day');
        });

        Schema::create('offboarding_tasks', function (Blueprint $table) {
            $table->id();
            $table->foreignId('offboarding_id')->constrained('offboarding_records')->cascadeOnDelete();
            $table->string('title', 120);
            $table->string('description', 300)->default('');
            $table->string('category', 24)->default('HR');
            $table->foreignId('assigned_to_employee_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->string('assigned_to_name', 120)->nullable();
            $table->date('due_date')->nullable();
            $table->string('status', 24)->default('Pending');
            $table->boolean('is_required')->default(true);
            $table->string('completion_notes', 300)->nullable();
            $table->timestamp('completed_at_utc')->nullable();
            $table->foreignId('completed_by_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
            $table->index(['offboarding_id', 'status']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('offboarding_tasks');
        Schema::dropIfExists('offboarding_records');
        Schema::dropIfExists('onboarding_tasks');
        Schema::dropIfExists('onboarding_records');
    }
};
