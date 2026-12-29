<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;
use Illuminate\Database\Eloquent\Relations\HasMany;

class PayrollRun extends Model
{
    protected $fillable = [
        'period_code', 'year', 'month', 'pay_frequency', 'base_currency', 'status',
        'total_gross_base_currency', 'total_net_base_currency', 'total_tax_base_currency',
        'item_count', 'approval_instance_id', 'created_by_user_id', 'finalized_at_utc',
    ];

    protected function casts(): array
    {
        return ['finalized_at_utc' => 'datetime'];
    }

    public function items(): HasMany
    {
        return $this->hasMany(PayrollItem::class);
    }
}
