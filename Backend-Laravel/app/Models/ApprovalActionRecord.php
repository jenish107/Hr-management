<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class ApprovalActionRecord extends Model
{
    protected $table = 'approval_actions';

    protected $fillable = [
        'instance_id', 'step_order', 'action', 'actor_user_id', 'actor_email',
        'actor_role', 'comment', 'timestamp_utc',
    ];

    protected function casts(): array
    {
        return ['timestamp_utc' => 'datetime'];
    }
}
