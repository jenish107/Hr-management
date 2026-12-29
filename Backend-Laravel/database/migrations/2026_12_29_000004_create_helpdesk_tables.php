<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('helpdesk_tickets', function (Blueprint $table) {
            $table->id();
            $table->string('ticket_number', 32)->unique();
            $table->foreignId('employee_id')->nullable()->constrained()->nullOnDelete();
            $table->foreignId('created_by_user_id')->constrained('users')->restrictOnDelete();
            $table->string('subject', 140);
            $table->string('description', 2000);
            $table->string('category', 24)->default('GeneralHR');
            $table->string('priority', 24)->default('Medium');
            $table->string('status', 32)->default('Open');
            $table->foreignId('assigned_to_employee_id')->nullable()->constrained('employees')->nullOnDelete();
            $table->string('assigned_to_name', 120)->nullable();
            $table->json('attachment_document_ids');
            $table->string('resolution_summary', 1000)->nullable();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamp('updated_at_utc')->useCurrent();
            $table->timestamp('resolved_at_utc')->nullable();
            $table->timestamp('closed_at_utc')->nullable();
            $table->timestamps();
            $table->index(['status', 'priority']);
            $table->index('created_by_user_id');
        });

        Schema::create('helpdesk_messages', function (Blueprint $table) {
            $table->id();
            $table->foreignId('ticket_id')->constrained('helpdesk_tickets')->cascadeOnDelete();
            $table->foreignId('sender_user_id')->constrained('users')->restrictOnDelete();
            $table->string('sender_name', 120);
            $table->string('sender_role', 40);
            $table->string('message', 2000);
            $table->json('attachment_document_ids');
            $table->boolean('is_internal_note')->default(false);
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
            $table->index(['ticket_id', 'created_at_utc']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('helpdesk_messages');
        Schema::dropIfExists('helpdesk_tickets');
    }
};
