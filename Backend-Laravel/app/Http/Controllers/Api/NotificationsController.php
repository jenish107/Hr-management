<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AnnouncementRecord;
use App\Models\NotificationRecord;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Http\Response as IlluminateResponse;

class NotificationsController extends Controller
{
    public function overview(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'page' => ['sometimes', 'integer', 'min:1'],
            'pageSize' => ['sometimes', 'integer', 'min:1', 'max:100'],
        ]);
        $userId = $request->user()->id;
        $items = $this->userNotifications($userId, $validated['page'] ?? 1, $validated['pageSize'] ?? 50);

        return response()->json([
            'unreadCount' => NotificationRecord::query()->where('recipient_user_id', $userId)->where('is_read', false)->count(),
            'items' => $items,
            'announcements' => AnnouncementRecord::query()->orderByDesc('created_at_utc')->get()
                ->map(fn (AnnouncementRecord $record): array => $this->announcementToApi($record)),
        ]);
    }

    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'page' => ['sometimes', 'integer', 'min:1'],
            'pageSize' => ['sometimes', 'integer', 'min:1', 'max:100'],
        ]);
        $userId = $request->user()->id;

        return response()->json([
            'unreadCount' => NotificationRecord::query()->where('recipient_user_id', $userId)->where('is_read', false)->count(),
            'items' => $this->userNotifications($userId, $validated['page'] ?? 1, $validated['pageSize'] ?? 50),
        ]);
    }

    public function unreadCount(Request $request): JsonResponse
    {
        return response()->json([
            'unreadCount' => NotificationRecord::query()
                ->where('recipient_user_id', $request->user()->id)
                ->where('is_read', false)
                ->count(),
        ]);
    }

    public function markRead(Request $request, int $id): JsonResponse
    {
        $notification = NotificationRecord::query()
            ->where('recipient_user_id', $request->user()->id)
            ->find($id);
        if ($notification === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $notification->update(['is_read' => true, 'read_at_utc' => now()->utc()]);

        return response()->json($this->notificationToApi($notification->refresh()));
    }

    public function markAllRead(Request $request): JsonResponse
    {
        $updated = NotificationRecord::query()
            ->where('recipient_user_id', $request->user()->id)
            ->where('is_read', false)
            ->update(['is_read' => true, 'read_at_utc' => now()->utc(), 'updated_at' => now()]);

        return response()->json(['updated' => $updated]);
    }

    public function destroy(Request $request, int $id): JsonResponse
    {
        $deleted = NotificationRecord::query()
            ->where('recipient_user_id', $request->user()->id)
            ->whereKey($id)
            ->delete();

        return $deleted > 0
            ? response()->json(['deleted' => true])
            : response()->json(['message' => 'Not Found'], 404);
    }

    public function send(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'recipientUserId' => ['required', 'integer', 'exists:users,id'],
            'title' => ['required', 'string', 'max:120'],
            'message' => ['required', 'string', 'max:2000'],
            'category' => ['sometimes', 'string', 'max:80'],
        ]);
        $record = $this->createNotification(
            (int) $validated['recipientUserId'],
            $validated['title'],
            $validated['message'],
            $validated['category'] ?? 'System',
        );

        return response()->json($this->notificationToApi($record));
    }

    public function announcements(): JsonResponse
    {
        return response()->json(AnnouncementRecord::query()->orderByDesc('created_at_utc')->get()
            ->map(fn (AnnouncementRecord $record): array => $this->announcementToApi($record)));
    }

    public function createAnnouncement(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'title' => ['required', 'string', 'max:120'],
            'content' => ['required', 'string', 'max:1000'],
            'audience' => ['sometimes', 'string', 'max:40'],
        ]);
        $user = $request->user();
        $record = AnnouncementRecord::query()->create([
            'title' => trim($validated['title']),
            'content' => trim($validated['content']),
            'audience' => $validated['audience'] ?? 'All',
            'created_by_user_id' => $user->id,
            'created_by_name' => $user->full_name,
            'created_at_utc' => now()->utc(),
        ]);

        return response()->json($this->announcementToApi($record));
    }

    public function stream(Request $request): IlluminateResponse
    {
        $userId = $request->user()->id;

        return response()->stream(function () use ($userId): void {
            set_time_limit(0);
            $lastId = (int) (NotificationRecord::query()->where('recipient_user_id', $userId)->max('id') ?? 0);
            echo "event: connected\ndata: {\"status\":\"ok\"}\n\n";
            if (ob_get_level() > 0) {
                ob_flush();
            }
            flush();
            $lastHeartbeat = time();

            while (! connection_aborted()) {
                $notifications = NotificationRecord::query()
                    ->where('recipient_user_id', $userId)
                    ->where('id', '>', $lastId)
                    ->orderBy('id')
                    ->get();
                foreach ($notifications as $notification) {
                    echo "event: notification\ndata: ".json_encode($this->notificationToApi($notification), JSON_THROW_ON_ERROR)."\n\n";
                    $lastId = $notification->id;
                }
                if ($notifications->isNotEmpty() || time() - $lastHeartbeat >= 25) {
                    if ($notifications->isEmpty()) {
                        echo ": heartbeat\n\n";
                        $lastHeartbeat = time();
                    }
                    if (ob_get_level() > 0) {
                        ob_flush();
                    }
                    flush();
                }
                sleep(1);
            }
        }, 200, [
            'Content-Type' => 'text/event-stream; charset=utf-8',
            'Cache-Control' => 'no-cache, no-store',
            'Connection' => 'keep-alive',
            'X-Accel-Buffering' => 'no',
        ]);
    }

    private function userNotifications(int $userId, int $page, int $pageSize): array
    {
        $safeSize = min(100, max(1, $pageSize));

        return NotificationRecord::query()->where('recipient_user_id', $userId)
            ->orderByDesc('created_at_utc')
            ->skip((max(1, $page) - 1) * $safeSize)
            ->take($safeSize)
            ->get()
            ->map(fn (NotificationRecord $record): array => $this->notificationToApi($record))
            ->all();
    }

    private function createNotification(
        int $recipientUserId,
        string $title,
        string $message,
        string $category = 'System',
        ?string $linkUrl = null,
        string $module = 'System',
        ?int $referenceId = null,
        string $type = 'Info',
    ): NotificationRecord {
        $cleanTitle = trim($title);
        $cleanMessage = trim($message);
        $duplicate = NotificationRecord::query()
            ->where('recipient_user_id', $recipientUserId)
            ->where('title', $cleanTitle)
            ->where('message', $cleanMessage)
            ->where('module', $module)
            ->where('reference_id', $referenceId)
            ->where('created_at_utc', '>=', now()->subSeconds(10))
            ->first();
        if ($duplicate !== null) {
            return $duplicate;
        }

        return NotificationRecord::query()->create([
            'recipient_user_id' => $recipientUserId,
            'title' => $cleanTitle,
            'message' => $cleanMessage,
            'type' => $type,
            'category' => $category,
            'module' => $module,
            'reference_id' => $referenceId,
            'link_url' => $linkUrl,
            'is_read' => false,
            'created_at_utc' => now()->utc(),
        ]);
    }

    private function notificationToApi(NotificationRecord $record): array
    {
        return [
            'id' => $record->id,
            'recipientUserId' => $record->recipient_user_id,
            'title' => $record->title,
            'message' => $record->message,
            'type' => $record->type,
            'category' => $record->category,
            'module' => $record->module,
            'referenceId' => $record->reference_id,
            'linkUrl' => $record->link_url,
            'isRead' => $record->is_read,
            'readAtUtc' => $record->read_at_utc?->toISOString(),
            'createdAtUtc' => $record->created_at_utc?->toISOString(),
        ];
    }

    private function announcementToApi(AnnouncementRecord $record): array
    {
        return [
            'id' => $record->id,
            'title' => $record->title,
            'content' => $record->content,
            'audience' => $record->audience,
            'createdByUserId' => $record->created_by_user_id,
            'createdByName' => $record->created_by_name,
            'createdAtUtc' => $record->created_at_utc?->toISOString(),
        ];
    }
}
