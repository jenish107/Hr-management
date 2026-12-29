<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('payroll_rules', function (Blueprint $table) {
            $table->id();
            $table->string('country', 80);
            $table->string('currency', 8);
            $table->date('effective_date');
            $table->string('pay_frequency', 20)->default('Monthly');
            $table->json('tax_brackets');
            $table->decimal('employee_contribution_percent', 6, 3)->default(0);
            $table->decimal('employer_contribution_percent', 6, 3)->default(0);
            $table->decimal('overtime_multiplier', 5, 2)->default(1.5);
            $table->unsignedSmallInteger('standard_working_days_per_month')->default(22);
            $table->unsignedSmallInteger('standard_hours_per_day')->default(8);
            $table->boolean('is_active')->default(true);
            $table->timestamps();
            $table->index(['country', 'effective_date', 'is_active']);
        });

        Schema::create('exchange_rates', function (Blueprint $table) {
            $table->id();
            $table->string('from_currency', 8);
            $table->string('to_currency', 8);
            $table->decimal('rate', 18, 8)->default(1);
            $table->date('effective_date');
            $table->string('source', 80)->default('Manual');
            $table->timestamps();
            $table->index(['from_currency', 'to_currency', 'effective_date']);
        });

        Schema::create('salary_structures', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->constrained()->cascadeOnDelete();
            $table->string('currency', 8);
            $table->string('pay_frequency', 20)->default('Monthly');
            $table->decimal('base_salary_monthly', 14, 2)->default(0);
            $table->json('allowances');
            $table->json('deductions');
            $table->date('effective_date');
            $table->boolean('is_active')->default(true);
            $table->timestamps();
            $table->index(['employee_id', 'is_active', 'effective_date']);
        });

        Schema::create('payroll_runs', function (Blueprint $table) {
            $table->id();
            $table->string('period_code', 7);
            $table->unsignedSmallInteger('year');
            $table->unsignedTinyInteger('month');
            $table->string('pay_frequency', 20)->default('Monthly');
            $table->string('base_currency', 8)->default('USD');
            $table->string('status', 24)->default('Draft')->index();
            $table->decimal('total_gross_base_currency', 16, 2)->default(0);
            $table->decimal('total_net_base_currency', 16, 2)->default(0);
            $table->decimal('total_tax_base_currency', 16, 2)->default(0);
            $table->unsignedInteger('item_count')->default(0);
            $table->unsignedBigInteger('approval_instance_id')->nullable();
            $table->foreignId('created_by_user_id')->constrained('users')->restrictOnDelete();
            $table->timestamp('finalized_at_utc')->nullable();
            $table->timestamps();
            $table->unique(['period_code', 'pay_frequency']);
        });

        Schema::create('payroll_items', function (Blueprint $table) {
            $table->id();
            $table->foreignId('payroll_run_id')->constrained()->cascadeOnDelete();
            $table->foreignId('employee_id')->constrained()->restrictOnDelete();
            $table->string('employee_code', 24);
            $table->string('employee_name', 120);
            $table->string('country', 80)->default('United States');
            $table->string('currency', 8)->default('USD');
            $table->decimal('exchange_rate_used', 18, 8)->default(1);
            $table->date('exchange_rate_date');
            $table->string('exchange_rate_source', 80)->default('Identity');
            $table->decimal('base_salary', 14, 2)->default(0);
            $table->decimal('allowances_total', 14, 2)->default(0);
            $table->decimal('bonuses', 14, 2)->default(0);
            $table->unsignedInteger('overtime_minutes')->default(0);
            $table->decimal('overtime_pay', 14, 2)->default(0);
            $table->decimal('unpaid_leave_days', 8, 2)->default(0);
            $table->decimal('unpaid_leave_deduction', 14, 2)->default(0);
            $table->decimal('gross_salary', 14, 2)->default(0);
            $table->decimal('tax_amount', 14, 2)->default(0);
            $table->decimal('statutory_contribution', 14, 2)->default(0);
            $table->decimal('employer_contribution', 14, 2)->default(0);
            $table->decimal('deductions_total', 14, 2)->default(0);
            $table->decimal('net_salary', 14, 2)->default(0);
            $table->decimal('net_salary_in_base_currency', 14, 2)->default(0);
            $table->unsignedBigInteger('rule_id_snapshot')->nullable();
            $table->date('rule_effective_date_snapshot')->nullable();
            $table->boolean('is_finalized')->default(false);
            $table->timestamps();
            $table->unique(['payroll_run_id', 'employee_id']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('payroll_items');
        Schema::dropIfExists('payroll_runs');
        Schema::dropIfExists('salary_structures');
        Schema::dropIfExists('exchange_rates');
        Schema::dropIfExists('payroll_rules');
    }
};
