<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class ExchangeRate extends Model
{
    protected $fillable = ['from_currency', 'to_currency', 'rate', 'effective_date', 'source'];

    protected function casts(): array
    {
        return ['effective_date' => 'date:Y-m-d', 'rate' => 'float'];
    }
}
