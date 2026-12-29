<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\DocumentMetadata;
use App\Models\Employee;
use App\Models\HelpdeskMessage;
use App\Models\HelpdeskTicket;
use App\Models\NotificationRecord;
use App\Models\Role;
use App\Models\User;
use Illuminate\Database\Eloquent\Builder;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;

class HelpdeskController extends Controller
{
    private const CATEGORIES = ['Payroll', 'Attendance', 'Leave', 'Documents', 'Benefits', 'ITSupport', 'GeneralHR'];
    private const PRIORITIES = ['Low', 'Medium', 'High', 'Urgent'];
    private const STATUSES = ['Open', 'Assigned', 'InProgress', 'WaitingForEmployee', 'Resolved', 'Closed', 'Reopened'];

    private const ALLOWED_TRANSITIONS = [
        'Open' => ['Assigned', 'InProgress', 'WaitingForEmployee', 'Resolved', 'Closed'],
        'Assigned' => ['InProgress', 'WaitingForEmployee', 'Resolved', 'Closed'],
        'InProgress' => ['Assigned', 'WaitingForEmployee', 'Resolved', 'Closed'],
        'WaitingForEmployee' => ['InProgress', 'Resolved', 'Closed'],
        'Resolved' => ['Closed', 'Reopened'],
        'Closed' => ['Reopened'],
        'Reopened' => ['Assigned', 'InProgress', 'WaitingForEmployee', 'Resolved', 'Closed'],
    ];

    public function overview(Request $request): JsonResponse
    {
        $validated = $this->filters($request);
        $actor = $this->actor($request->user());
        $tickets = $this->tickets($actor, $validated);

        return response()->json([
            'summary' => $this->summaryForTickets($this->tickets($actor, [])),
            'items' => $tickets,
        ]);
    }

    public function summary(Request $request): JsonResponse
    {
        $actor = $this->actor($request->user());

        return response()->json($this->summaryForTickets($this->tickets($actor, [])));
    }

    public function index(Request $request): JsonResponse
    {
        $validated = $this->filters($request);

        return response()->json($this->tickets($this->actor($request->user()), $validated));
    }

    public function show(Request $request, int $id): JsonResponse
    {
        $ticket = HelpdeskTicket::query()->with(['employee.department', 'creator'])->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $this->canAccess($ticket, $actor)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $messages = $ticket->messages()
            ->when(! $actor['canInternalNote'], fn (Builder $query) => $query->where('is_internal_note', false))
            ->orderBy('created_at_utc')
            ->get()
            ->map(fn (HelpdeskMessage $message): array => $this->messageToApi($message));
        $documentIds = $ticket->attachment_document_ids ?? [];
        $documents = DocumentMetadata::query()->whereIn('id', $documentIds)->get()
            ->map(fn (DocumentMetadata $document): array => $this->documentToApi($document));

        return response()->json([
            'ticket' => $this->ticketToApi($ticket, $messages->count()),
            'messages' => $messages,
            'attachments' => $documents,
        ]);
    }

    public function store(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'subject' => ['required', 'string', 'max:140'],
            'description' => ['required', 'string', 'max:2000'],
            'category' => ['sometimes', 'string', 'in:'.implode(',', self::CATEGORIES)],
            'priority' => ['sometimes', 'string', 'in:'.implode(',', self::PRIORITIES)],
        ]);
        $actor = $request->user();
        $ticket = DB::transaction(function () use ($validated, $actor): HelpdeskTicket {
            $ticket = HelpdeskTicket::query()->create([
                'ticket_number' => 'HD-TMP-'.bin2hex(random_bytes(6)),
                'employee_id' => $this->resolveEmployeeId($actor),
                'created_by_user_id' => $actor->id,
                'subject' => trim($validated['subject']),
                'description' => trim($validated['description']),
                'category' => $validated['category'] ?? 'GeneralHR',
                'priority' => $validated['priority'] ?? 'Medium',
                'status' => 'Open',
                'attachment_document_ids' => [],
                'created_at_utc' => now()->utc(),
                'updated_at_utc' => now()->utc(),
            ]);
            $ticket->update(['ticket_number' => sprintf('HD-%s-%04d', now()->utc()->year, $ticket->id)]);

            return $ticket->fresh();
        });
        $this->audit($request, 'helpdesk.ticket_created', $ticket, [
            'ticketNumber' => $ticket->ticket_number,
            'category' => $ticket->category,
            'priority' => $ticket->priority,
        ]);

        return response()->json($this->ticketToApi($ticket, 0), 201);
    }

    public function update(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'subject' => ['required', 'string', 'max:140'],
            'description' => ['required', 'string', 'max:2000'],
            'category' => ['required', 'string', 'in:'.implode(',', self::CATEGORIES)],
            'priority' => ['required', 'string', 'in:'.implode(',', self::PRIORITIES)],
        ]);
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Ticket not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $actor['canManage'] && $ticket->created_by_user_id !== $actor['user']->id) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        if ($ticket->status === 'Closed') {
            return response()->json(['message' => 'Closed tickets cannot be edited. Reopen the ticket first.'], 409);
        }
        $ticket->update([
            'subject' => trim($validated['subject']),
            'description' => trim($validated['description']),
            'category' => $validated['category'],
            'priority' => $validated['priority'],
            'updated_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'helpdesk.ticket_updated', $ticket, [
            'category' => $ticket->category, 'priority' => $ticket->priority,
        ]);

        return response()->json($this->ticketToApi($ticket->refresh(), $ticket->messages()->count()));
    }

    public function assign(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'assignedToEmployeeId' => ['required', 'integer', 'min:1', 'exists:employees,id'],
        ]);
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Ticket not found.'], 404);
        }
        if ($ticket->status === 'Closed') {
            return response()->json(['message' => 'Closed tickets cannot be assigned.'], 409);
        }
        $employee = Employee::query()->findOrFail($validated['assignedToEmployeeId']);
        $ticket->update([
            'assigned_to_employee_id' => $employee->id,
            'assigned_to_name' => trim($employee->first_name.' '.$employee->last_name),
            'status' => in_array($ticket->status, ['Open', 'Reopened'], true) ? 'Assigned' : $ticket->status,
            'updated_at_utc' => now()->utc(),
        ]);
        $ticket->refresh();
        $this->audit($request, 'helpdesk.ticket_assigned', $ticket, [
            'assignedToEmployeeId' => $employee->id, 'assignedToName' => $ticket->assigned_to_name,
        ]);
        $this->notifyEmployee($employee->id, 'Ticket Assigned', "Helpdesk ticket {$ticket->ticket_number} has been assigned to you.", $ticket->id);
        $this->notifyUser($ticket->created_by_user_id, 'Ticket Assigned', "Your ticket {$ticket->ticket_number} has been assigned to HR.", $ticket->id);

        return response()->json($this->ticketToApi($ticket, $ticket->messages()->count()));
    }

    public function addMessage(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'message' => ['required', 'string', 'max:2000'],
            'attachmentDocumentIds' => ['sometimes', 'nullable', 'array'],
            'attachmentDocumentIds.*' => ['integer', 'min:1'],
        ]);
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Ticket not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $this->canAccess($ticket, $actor)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $result = $this->createMessage($request, $ticket, $validated, false);
        if ($result instanceof JsonResponse) {
            return $result;
        }
        if ($ticket->created_by_user_id !== $actor['user']->id) {
            $this->notifyUser($ticket->created_by_user_id, 'New Helpdesk Reply', "There is a new reply on ticket {$ticket->ticket_number}.", $ticket->id);
        } elseif ($ticket->assigned_to_employee_id !== null) {
            $this->notifyEmployee($ticket->assigned_to_employee_id, 'New Helpdesk Reply', "Employee replied on ticket {$ticket->ticket_number}.", $ticket->id);
        }

        return response()->json($this->messageToApi($result));
    }

    public function addInternalNote(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'message' => ['required', 'string', 'max:2000'],
            'attachmentDocumentIds' => ['sometimes', 'nullable', 'array'],
            'attachmentDocumentIds.*' => ['integer', 'min:1'],
        ]);
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Ticket not found.'], 404);
        }
        $message = $this->createMessage($request, $ticket, $validated, true);
        if ($message instanceof JsonResponse) {
            return $message;
        }
        $this->audit($request, 'helpdesk.internal_note_added', $ticket, ['messageId' => $message->id]);

        return response()->json($this->messageToApi($message));
    }

    public function updateStatus(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'status' => ['required', 'string', 'in:'.implode(',', self::STATUSES)],
            'resolutionSummary' => ['sometimes', 'nullable', 'string', 'max:1000'],
        ]);
        $result = $this->changeStatus($id, $validated['status'], $validated['resolutionSummary'] ?? null);
        if ($result instanceof JsonResponse) {
            return $result;
        }
        $this->audit($request, 'helpdesk.status_updated', $result, ['status' => $result->status]);
        $this->notifyUser($result->created_by_user_id, 'Ticket Status Updated', "Ticket {$result->ticket_number} is now {$result->status}.", $result->id);

        return response()->json($this->ticketToApi($result, $result->messages()->count()));
    }

    public function linkAttachment(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'documentId' => ['required', 'integer', 'min:1', 'exists:documents,id'],
        ]);
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Ticket not found.'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $this->canAccess($ticket, $actor)) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $document = DocumentMetadata::query()->findOrFail($validated['documentId']);
        $canManageDocs = $actor['canManage'] || $this->hasPermission($actor['user'], 'document.manage');
        if (! $canManageDocs) {
            $ownEmployeeId = $this->resolveEmployeeId($actor['user']);
            if ($document->uploaded_by_user_id !== $actor['user']->id
                && ($ownEmployeeId === null || $document->employee_id !== $ownEmployeeId)) {
                return response()->json(['message' => 'You are not authorized to attach this document.'], 403);
            }
        }
        $ids = $ticket->attachment_document_ids ?? [];
        $ids[] = (int) $document->id;
        $ticket->update([
            'attachment_document_ids' => array_values(array_unique($ids)),
            'updated_at_utc' => now()->utc(),
        ]);
        $this->audit($request, 'helpdesk.attachment_linked', $ticket, ['documentId' => $document->id]);

        return response()->json($this->ticketToApi($ticket->refresh(), $ticket->messages()->count()));
    }

    public function close(Request $request, int $id): JsonResponse
    {
        $validated = $request->validate([
            'resolutionSummary' => ['sometimes', 'nullable', 'string', 'max:1000'],
        ]);
        $result = $this->changeStatus($id, 'Closed', $validated['resolutionSummary'] ?? null);
        if ($result instanceof JsonResponse) {
            return $result;
        }
        $this->audit($request, 'helpdesk.ticket_closed', $result, ['status' => $result->status]);
        $this->notifyUser($result->created_by_user_id, 'Ticket Closed', "Your helpdesk ticket {$result->ticket_number} has been closed.", $result->id, 'Success');

        return response()->json($this->ticketToApi($result, $result->messages()->count()));
    }

    public function reopen(Request $request, int $id): JsonResponse
    {
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $actor = $this->actor($request->user());
        if (! $actor['canManage'] && $ticket->created_by_user_id !== $actor['user']->id) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $result = $this->changeStatus($id, 'Reopened', null);
        if ($result instanceof JsonResponse) {
            return $result;
        }
        $this->audit($request, 'helpdesk.ticket_reopened', $result, ['status' => $result->status]);

        return response()->json($this->ticketToApi($result, $result->messages()->count()));
    }

    private function filters(Request $request): array
    {
        return $request->validate([
            'status' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::STATUSES)],
            'category' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::CATEGORIES)],
            'priority' => ['sometimes', 'nullable', 'string', 'in:'.implode(',', self::PRIORITIES)],
            'search' => ['sometimes', 'nullable', 'string', 'max:200'],
        ]);
    }

    private function tickets(array $actor, array $filters): array
    {
        $query = HelpdeskTicket::query()->with(['employee.department', 'creator'])
            ->withCount(['messages' => fn (Builder $messages) => $messages->when(
                ! $actor['canInternalNote'],
                fn (Builder $builder) => $builder->where('is_internal_note', false),
            )])
            ->orderByDesc('updated_at_utc');
        foreach (['status', 'category', 'priority'] as $field) {
            if (! empty($filters[$field])) {
                $query->where($field, $filters[$field]);
            }
        }
        if (! $actor['canManage'] && ! $actor['canAssign']) {
            $userId = $actor['user']->id;
            $employeeId = $this->resolveEmployeeId($actor['user']);
            $query->where(function (Builder $builder) use ($userId, $employeeId): void {
                $builder->where('created_by_user_id', $userId);
                if ($employeeId !== null) {
                    $builder->orWhere('employee_id', $employeeId)->orWhere('assigned_to_employee_id', $employeeId);
                }
            });
        }
        $tickets = $query->get();
        if (! empty($filters['search'])) {
            $needle = mb_strtolower(trim($filters['search']));
            $tickets = $tickets->filter(function (HelpdeskTicket $ticket) use ($needle): bool {
                $values = [
                    $ticket->ticket_number,
                    $ticket->subject,
                    $ticket->description,
                    trim(($ticket->employee?->first_name ?? '').' '.($ticket->employee?->last_name ?? '')),
                    $ticket->creator?->full_name ?? '',
                ];

                return collect($values)->contains(fn (string $value): bool => str_contains(mb_strtolower($value), $needle));
            })->values();
        }

        return $tickets->map(fn (HelpdeskTicket $ticket): array => $this->ticketToApi($ticket, $ticket->messages_count))->all();
    }

    private function summaryForTickets(array $tickets): array
    {
        return [
            'totalTickets' => count($tickets),
            'openCount' => count(array_filter($tickets, fn (array $ticket): bool => in_array($ticket['status'], ['Open', 'Reopened'], true))),
            'inProgressCount' => count(array_filter($tickets, fn (array $ticket): bool => in_array($ticket['status'], ['Assigned', 'InProgress'], true))),
            'waitingForEmployeeCount' => count(array_filter($tickets, fn (array $ticket): bool => $ticket['status'] === 'WaitingForEmployee')),
            'resolvedOrClosedCount' => count(array_filter($tickets, fn (array $ticket): bool => in_array($ticket['status'], ['Resolved', 'Closed'], true))),
            'urgentOrHighCount' => count(array_filter($tickets, fn (array $ticket): bool =>
                ! in_array($ticket['status'], ['Resolved', 'Closed'], true) && in_array($ticket['priority'], ['High', 'Urgent'], true))),
        ];
    }

    private function createMessage(Request $request, HelpdeskTicket $ticket, array $validated, bool $isInternal): HelpdeskMessage|JsonResponse
    {
        if ($ticket->status === 'Closed' && ! $isInternal) {
            return response()->json(['message' => 'Cannot post replies to a closed ticket. Reopen it first.'], 409);
        }
        $user = $request->user();
        $messageText = trim($validated['message']);
        $duplicate = HelpdeskMessage::query()
            ->where('ticket_id', $ticket->id)
            ->where('sender_user_id', $user->id)
            ->where('is_internal_note', $isInternal)
            ->where('message', $messageText)
            ->where('created_at_utc', '>=', now()->subSeconds(5))
            ->first();
        if ($duplicate !== null) {
            return response()->json(['message' => 'Duplicate message detected. Please wait a moment before sending again.'], 409);
        }
        $message = DB::transaction(function () use ($ticket, $user, $request, $validated, $isInternal, $messageText): HelpdeskMessage {
            $message = $ticket->messages()->create([
                'sender_user_id' => $user->id,
                'sender_name' => $user->full_name,
                'sender_role' => $user->role,
                'message' => $messageText,
                'attachment_document_ids' => $validated['attachmentDocumentIds'] ?? [],
                'is_internal_note' => $isInternal,
                'created_at_utc' => now()->utc(),
            ]);
            $ticket->update(['updated_at_utc' => now()->utc()]);

            return $message;
        });

        return $message;
    }

    private function changeStatus(int $id, string $nextStatus, ?string $resolutionSummary): HelpdeskTicket|JsonResponse
    {
        $ticket = HelpdeskTicket::query()->find($id);
        if ($ticket === null) {
            return response()->json(['message' => 'Ticket not found.'], 404);
        }
        if ($ticket->status !== $nextStatus && ! in_array($nextStatus, self::ALLOWED_TRANSITIONS[$ticket->status] ?? [], true)) {
            return response()->json([
                'message' => "Invalid status transition from '{$ticket->status}' to '{$nextStatus}'.",
            ], 409);
        }
        if ($ticket->status === $nextStatus) {
            return $ticket;
        }
        $changes = ['status' => $nextStatus, 'updated_at_utc' => now()->utc()];
        if ($resolutionSummary !== null && trim($resolutionSummary) !== '') {
            $changes['resolution_summary'] = trim($resolutionSummary);
        }
        if ($nextStatus === 'Resolved') {
            $changes['resolved_at_utc'] = now()->utc();
        }
        if ($nextStatus === 'Closed') {
            $changes['closed_at_utc'] = now()->utc();
        }
        if ($nextStatus === 'Reopened') {
            $changes['closed_at_utc'] = null;
        }
        $ticket->update($changes);

        return $ticket->refresh();
    }

    private function actor(User $user): array
    {
        $permissions = Role::query()->with('permissions')->where('code', $user->role)->first()?->permissions
            ->pluck('key')->all() ?? [];
        $isSuper = $user->role === 'SuperAdmin';

        return [
            'user' => $user,
            'canManage' => $isSuper || in_array('helpdesk.manage', $permissions, true),
            'canAssign' => $isSuper || in_array('helpdesk.assign', $permissions, true),
            'canInternalNote' => $isSuper || in_array('helpdesk.internal_note', $permissions, true),
        ];
    }

    private function canAccess(HelpdeskTicket $ticket, array $actor): bool
    {
        if ($actor['canManage'] || $actor['canAssign'] || $ticket->created_by_user_id === $actor['user']->id) {
            return true;
        }
        $employeeId = $this->resolveEmployeeId($actor['user']);

        return $employeeId !== null && ($ticket->employee_id === $employeeId || $ticket->assigned_to_employee_id === $employeeId);
    }

    private function resolveEmployeeId(User $user): ?int
    {
        if ($user->employee_id !== null) {
            return (int) $user->employee_id;
        }
        $employeeId = Employee::query()->where('email', $user->email)->value('id');

        return $employeeId === null ? null : (int) $employeeId;
    }

    private function hasPermission(User $user, string $permission): bool
    {
        return Role::query()->with('permissions')->where('code', $user->role)->first()?->permissions
            ->contains('key', $permission) ?? false;
    }

    private function ticketToApi(HelpdeskTicket $ticket, int $messageCount): array
    {
        $employee = $ticket->employee;
        $creator = $ticket->creator;

        return [
            'id' => $ticket->id,
            'ticketNumber' => $ticket->ticket_number,
            'employeeId' => $ticket->employee_id,
            'createdByUserId' => $ticket->created_by_user_id,
            'employeeName' => $employee
                ? trim($employee->first_name.' '.$employee->last_name)
                : ($creator?->full_name ?? 'Employee'),
            'employeeEmail' => $employee?->email ?? $creator?->email ?? '-',
            'departmentName' => $employee?->department?->name ?? '-',
            'subject' => $ticket->subject,
            'description' => $ticket->description,
            'category' => $ticket->category,
            'priority' => $ticket->priority,
            'status' => $ticket->status,
            'assignedToEmployeeId' => $ticket->assigned_to_employee_id,
            'assignedToName' => $ticket->assigned_to_name,
            'attachmentDocumentIds' => $ticket->attachment_document_ids ?? [],
            'resolutionSummary' => $ticket->resolution_summary,
            'createdAtUtc' => $ticket->created_at_utc?->toISOString(),
            'updatedAtUtc' => $ticket->updated_at_utc?->toISOString(),
            'resolvedAtUtc' => $ticket->resolved_at_utc?->toISOString(),
            'closedAtUtc' => $ticket->closed_at_utc?->toISOString(),
            'messageCount' => $messageCount,
        ];
    }

    private function messageToApi(HelpdeskMessage $message): array
    {
        return [
            'id' => $message->id,
            'ticketId' => $message->ticket_id,
            'senderUserId' => $message->sender_user_id,
            'senderName' => $message->sender_name,
            'senderRole' => $message->sender_role,
            'message' => $message->message,
            'attachmentDocumentIds' => $message->attachment_document_ids ?? [],
            'isInternalNote' => $message->is_internal_note,
            'createdAtUtc' => $message->created_at_utc?->toISOString(),
        ];
    }

    private function documentToApi(DocumentMetadata $document): array
    {
        return [
            'id' => $document->id,
            'employeeId' => $document->employee_id,
            'title' => $document->title,
            'category' => $document->category,
            'originalFileName' => $document->original_file_name,
            'storedFileName' => basename($document->stored_file_name),
            'contentType' => $document->content_type,
            'sizeBytes' => $document->size_bytes,
            'sha256Checksum' => $document->sha256_checksum,
            'expiryDate' => $document->expiry_date?->toDateString(),
            'isVerified' => $document->is_verified,
            'uploadedByUserId' => $document->uploaded_by_user_id,
            'uploadedAtUtc' => $document->uploaded_at_utc?->toISOString(),
        ];
    }

    private function notifyUser(int $userId, string $title, string $message, int $referenceId, string $type = 'Info'): void
    {
        if (! User::query()->whereKey($userId)->where('is_active', true)->exists()) {
            return;
        }
        $duplicate = NotificationRecord::query()
            ->where('recipient_user_id', $userId)
            ->where('title', $title)
            ->where('message', $message)
            ->where('module', 'Helpdesk')
            ->where('reference_id', $referenceId)
            ->where('created_at_utc', '>=', now()->subSeconds(10))
            ->exists();
        if ($duplicate) {
            return;
        }
        NotificationRecord::query()->create([
            'recipient_user_id' => $userId,
            'title' => $title,
            'message' => $message,
            'module' => 'Helpdesk',
            'reference_id' => $referenceId,
            'type' => $type,
            'category' => 'Helpdesk',
            'link_url' => "/helpdesk/{$referenceId}",
            'is_read' => false,
            'created_at_utc' => now()->utc(),
        ]);
    }

    private function notifyEmployee(int $employeeId, string $title, string $message, int $referenceId): void
    {
        $user = User::query()->where('employee_id', $employeeId)->where('is_active', true)->first();
        if ($user !== null) {
            $this->notifyUser($user->id, $title, $message, $referenceId);
        }
    }

    private function audit(Request $request, string $action, HelpdeskTicket $ticket, array $after): void
    {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user->id,
            'actor_email' => $user->email,
            'actor_role' => $user->role,
            'action' => $action,
            'module' => 'Helpdesk',
            'entity_type' => 'HelpdeskTicket',
            'entity_id' => (string) $ticket->id,
            'after_json' => json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now(),
        ]);
    }
}
