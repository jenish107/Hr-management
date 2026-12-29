<?php

namespace App\Models;

use Illuminate\Database\Eloquent\Model;

class AnnouncementRecord extends Model
{
    protected $table = 'announcements';

    protected $fillable = [
        'title', 'content', 'audience', 'created_by_user_id', 'created_by_name', 'created_at_utc',
    ];

    protected function casts(): array
    {
        return ['created_at_utc' => 'datetime'];
    }
}
