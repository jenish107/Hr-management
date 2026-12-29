<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\HasMany;

class ApprovalInstance extends Model
{
    protected $fillable = [
        'workflow_id', 'workflow_name_snapshot', 'module', 'entity_type', 'entity_id',
        'requester_employee_id', 'requester_user_id', 'current_step_order', 'status',
        'step_snapshots', 'completed_at_utc',
    ];

    protected function casts(): array
    {
        return ['step_snapshots' => 'array', 'completed_at_utc' => 'datetime'];
    }

    public function actions(): HasMany
    {
        return $this->hasMany(ApprovalActionRecord::class, 'instance_id')->orderBy('timestamp_utc');
    }
}
