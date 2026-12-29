<?php

use Illuminate\Database\Migrations\Migration;
use Illuminate\Database\Schema\Blueprint;
use Illuminate\Support\Facades\Schema;

return new class extends Migration
{
    public function up(): void
    {
        Schema::create('notifications', function (Blueprint $table) {
            $table->id();
            $table->foreignId('recipient_user_id')->constrained('users')->cascadeOnDelete();
            $table->string('title', 120);
            $table->text('message');
            $table->string('type', 24)->default('Info');
            $table->string('category', 80)->default('System');
            $table->string('module', 80)->default('System');
            $table->unsignedBigInteger('reference_id')->nullable();
            $table->string('link_url', 300)->nullable();
            $table->boolean('is_read')->default(false);
            $table->timestamp('read_at_utc')->nullable();
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
            $table->index(['recipient_user_id', 'created_at_utc']);
            $table->index(['recipient_user_id', 'is_read']);
        });

        Schema::create('announcements', function (Blueprint $table) {
            $table->id();
            $table->string('title', 120);
            $table->string('content', 1000);
            $table->string('audience', 40)->default('All');
            $table->foreignId('created_by_user_id')->constrained('users')->restrictOnDelete();
            $table->string('created_by_name', 120);
            $table->timestamp('created_at_utc')->useCurrent();
            $table->timestamps();
        });

        Schema::create('documents', function (Blueprint $table) {
            $table->id();
            $table->foreignId('employee_id')->nullable()->constrained()->nullOnDelete();
            $table->string('title', 120);
            $table->string('category', 80)->default('Policy');
            $table->string('original_file_name', 255);
            $table->string('stored_file_name', 100)->unique();
            $table->string('content_type', 160)->default('application/octet-stream');
            $table->unsignedBigInteger('size_bytes');
            $table->char('sha256_checksum', 64);
            $table->date('expiry_date')->nullable();
            $table->boolean('is_verified')->default(false);
            $table->foreignId('uploaded_by_user_id')->constrained('users')->restrictOnDelete();
            $table->timestamp('uploaded_at_utc')->useCurrent();
            $table->timestamps();
            $table->index(['employee_id', 'category']);
        });
    }

    public function down(): void
    {
        Schema::dropIfExists('documents');
        Schema::dropIfExists('announcements');
        Schema::dropIfExists('notifications');
    }
};
