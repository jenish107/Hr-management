<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('approval_workflows', function (Blueprint $table) {
            $table->id();
            $table->string('name', 100);
            $table->string('module', 40)->index();
            $table->string('description', 240)->default('');
            $table->foreignId('department_id')->nullable()->constrained()->nullOnDelete();
            $table->boolean('is_active')->default(true);
            $table->timestamps();
        });

        Schema::create('approval_workflow_steps', function (Blueprint $table) {
            $table->id();
            $table->foreignId('workflow_id')->constrained('approval_workflows')->cascadeOnDelete();
            $table->unsignedSmallInteger('step_order');
            $table->string('name', 80);
            $table->string('approver_type', 24)->default('Role');
            $table->string('approver_role', 24)->nullable();
            $table->foreignId('approver_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->boolean('is_parallel')->default(false);
            $table->boolean('is_required')->default(true);
            $table->timestamps();
            $table->unique(['workflow_id', 'step_order']);
        });

        Schema::create('approval_instances', function (Blueprint $table) {
            $table->id();
            $table->foreignId('workflow_id')->constrained('approval_workflows')->restrictOnDelete();
            $table->string('workflow_name_snapshot', 100);
            $table->string('module', 40)->index();
            $table->string('entity_type', 80);
            $table->unsignedBigInteger('entity_id');
            $table->foreignId('requester_employee_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->foreignId('requester_user_id')->nullable()->constrained('users')->nullOnDelete();
            $table->unsignedSmallInteger('current_step_order')->default(1);
            $table->string('status', 24)->default('Pending')->index();
            $table->json('step_snapshots');
            $table->timestamp('completed_at_utc')->nullable();
            $table->timestamps();
            $table->index(['module', 'entity_id']);
        });

        Schema::create('approval_actions', function (Blueprint $table) {
            $table->id();
            $table->foreignId('instance_id')->constrained('approval_instances')->cascadeOnDelete();
            $table->unsignedSmallInteger('step_order');
            $table->string('action', 24);
            $table->foreignId('actor_user_id')->constrained('users')->restrictOnDelete();
            $table->string('actor_email', 120);
            $table->string('actor_role', 40);
            $table->string('comment', 240)->nullable();
            $table->timestamp('timestamp_utc')->useCurrent()->index();
            $table->timestamps();
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('approval_actions');
        Schema::dropIfExists('approval_instances');
        Schema::dropIfExists('approval_workflow_steps');
        Schema::dropIfExists('approval_workflows');
    }
};
