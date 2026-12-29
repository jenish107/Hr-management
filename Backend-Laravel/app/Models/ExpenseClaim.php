<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class ExpenseClaim extends Model
{
    protected $fillable = [
        'employee_id', 'employee_name', 'category', 'amount', 'currency', 'description',
        'receipt_url', 'status', 'approval_instance_id', 'reviewed_by_user_id',
        'reviewer_comment', 'reimbursed_at_utc', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return [
            'amount' => 'float',
            'reimbursed_at_utc' => 'datetime',
            'created_at_utc' => 'datetime',
        ];
    }
}
