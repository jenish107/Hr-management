<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class ApprovalWorkflowStep extends Model
{
    protected $fillable = [
        'workflow_id', 'step_order', 'name', 'approver_type', 'approver_role',
        'approver_user_id', 'is_parallel', 'is_required',
    ];

    protected function casts(): array
    {
        return ['is_parallel' => 'boolean', 'is_required' => 'boolean'];
    }
}
