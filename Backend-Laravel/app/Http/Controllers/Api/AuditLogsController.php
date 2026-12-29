<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;

class AuditLogsController extends Controller
{
    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'module' => ['sometimes', 'nullable', 'string', 'max:80'],
            'action' => ['sometimes', 'nullable', 'string', 'max:120'],
            'actorUserId' => ['sometimes', 'nullable', 'integer'],
            'startDate' => ['sometimes', 'nullable', 'date'],
            'endDate' => ['sometimes', 'nullable', 'date'],
            'page' => ['sometimes', 'integer', 'min:1'],
            'pageSize' => ['sometimes', 'integer', 'min:1', 'max:100'],
        ]);
        if (isset($validated['startDate'], $validated['endDate']) && $validated['startDate'] > $validated['endDate']) {
            return response()->json(['message' => 'Start date cannot be later than end date.'], 400);
        }

        $query = AuditLog::query();
        if (! empty($validated['module'])) {
            $query->where('module', trim($validated['module']));
        }
        if (! empty($validated['action'])) {
            $query->where('action', trim($validated['action']));
        }
        if (isset($validated['actorUserId'])) {
            $query->where('actor_user_id', $validated['actorUserId']);
        }
        if (! empty($validated['startDate'])) {
            $query->where('timestamp_utc', '>=', $validated['startDate']);
        }
        if (! empty($validated['endDate'])) {
            $query->where('timestamp_utc', '<=', $validated['endDate']);
        }

        $totalCount = (clone $query)->count();
        $pageSize = min(100, max(1, (int) ($validated['pageSize'] ?? 30)));
        $totalPages = max(1, (int) ceil($totalCount / $pageSize));
        $page = min(max(1, (int) ($validated['page'] ?? 1)), $totalPages);
        $items = $query
            ->orderByDesc('timestamp_utc')
            ->orderByDesc('id')
            ->skip(($page - 1) * $pageSize)
            ->take($pageSize)
            ->get()
            ->map(fn (AuditLog $log): array => [
                'id' => $log->id,
                'actorUserId' => $log->actor_user_id,
                'actorEmail' => $log->actor_email,
                'actorRole' => $log->actor_role,
                'action' => $log->action,
                'module' => $log->module,
                'entityType' => $log->entity_type,
                'entityId' => $log->entity_id,
                'beforeJson' => $log->before_json,
                'afterJson' => $log->after_json,
                'ipAddress' => $log->ip_address,
                'userAgent' => $log->user_agent,
                'notes' => $log->notes,
                'timestampUtc' => $log->timestamp_utc?->toISOString(),
            ]);

        return response()->json([
            'items' => $items,
            'totalCount' => $totalCount,
            'page' => $page,
            'pageSize' => $pageSize,
            'totalPages' => $totalPages,
        ]);
    }
}
