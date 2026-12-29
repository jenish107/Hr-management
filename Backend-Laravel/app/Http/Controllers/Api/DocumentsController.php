<?php

namespace App\Http\Controllers\Api;

use App\Http\Controllers\Controller;
use App\Models\AuditLog;
use App\Models\DocumentMetadata;
use App\Models\Employee;
use App\Models\NotificationRecord;
use App\Models\Role;
use App\Models\User;
use Illuminate\Http\JsonResponse;
use Illuminate\Http\Request;
use Illuminate\Support\Facades\DB;
use Illuminate\Support\Facades\Storage;
use RuntimeException;
use Throwable;

class DocumentsController extends Controller
{
    private const ALLOWED_EXTENSIONS = ['pdf', 'doc', 'docx', 'png', 'jpg', 'jpeg', 'txt', 'csv', 'xlsx'];

    public function index(Request $request): JsonResponse
    {
        $validated = $request->validate(['category' => ['sometimes', 'nullable', 'string', 'max:80']]);
        $query = DocumentMetadata::query()->orderByDesc('uploaded_at_utc');
        if (! empty($validated['category'])) {
            $query->where('category', trim($validated['category']));
        }
        $scope = $this->scopeEmployeeIds($request->user());
        if ($scope !== null) {
            $query->where(function ($builder) use ($scope): void {
                $builder->whereNull('employee_id')->orWhereIn('employee_id', $scope);
            });
        }

        return response()->json($query->get()->map(fn (DocumentMetadata $document): array => $this->toApi($document)));
    }

    public function upload(Request $request): JsonResponse
    {
        $validated = $request->validate([
            'file' => ['required', 'file', 'max:10240'],
            'title' => ['sometimes', 'nullable', 'string', 'max:120'],
            'category' => ['sometimes', 'nullable', 'string', 'max:80'],
            'employeeId' => ['sometimes', 'nullable', 'integer', 'exists:employees,id'],
            'expiryDate' => ['sometimes', 'nullable', 'date'],
        ]);
        $user = $request->user();
        $employeeId = $validated['employeeId'] ?? null;
        $scope = $this->scopeEmployeeIds($user);
        $canManage = $this->canManageDocuments($user);
        if ($employeeId !== null) {
            if ($scope !== null && ! in_array((int) $employeeId, $scope, true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }
        } elseif (! $canManage) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }

        $file = $request->file('file');
        $extension = strtolower($file->getClientOriginalExtension());
        if ($extension === '' || ! in_array($extension, self::ALLOWED_EXTENSIONS, true)) {
            return response()->json([
                'message' => "File type '.{$extension}' is not allowed. Permitted: .pdf, .doc, .docx, .png, .jpg, .jpeg, .txt, .csv, .xlsx.",
            ], 400);
        }
        if ($file->getSize() <= 0) {
            return response()->json(['message' => 'File is empty.'], 400);
        }

        $storedName = bin2hex(random_bytes(16)).'.'.$extension;
        $storedPath = Storage::disk('local')->putFileAs('hr-documents', $file, $storedName);
        if ($storedPath === false) {
            throw new RuntimeException('Unable to store uploaded document.');
        }
        $fullPath = Storage::disk('local')->path($storedPath);
        $checksum = hash_file('sha256', $fullPath);
        if ($checksum === false) {
            Storage::disk('local')->delete($storedPath);
            throw new RuntimeException('Unable to calculate uploaded document checksum.');
        }

        try {
            $document = DB::transaction(fn (): DocumentMetadata => DocumentMetadata::query()->create([
                'employee_id' => $employeeId,
                'title' => trim($validated['title'] ?? '') ?: pathinfo($file->getClientOriginalName(), PATHINFO_FILENAME),
                'category' => trim($validated['category'] ?? '') ?: 'Policy',
                'original_file_name' => basename($file->getClientOriginalName()),
                'stored_file_name' => $storedPath,
                'content_type' => $file->getMimeType() ?: 'application/octet-stream',
                'size_bytes' => $file->getSize(),
                'sha256_checksum' => strtoupper($checksum),
                'expiry_date' => $validated['expiryDate'] ?? null,
                'is_verified' => false,
                'uploaded_by_user_id' => $user->id,
                'uploaded_at_utc' => now()->utc(),
            ]));
        } catch (Throwable $exception) {
            Storage::disk('local')->delete($storedPath);
            throw $exception;
        }

        $this->audit($request, 'document.uploaded', $document->id, [
            'originalFileName' => $document->original_file_name,
            'category' => $document->category,
            'sizeBytes' => $document->size_bytes,
        ]);
        if ($employeeId !== null) {
            $recipient = User::query()->where('employee_id', $employeeId)->where('is_active', true)->first();
            if ($recipient !== null) {
                NotificationRecord::query()->create([
                    'recipient_user_id' => $recipient->id,
                    'title' => 'New Document Uploaded',
                    'message' => "A new document ({$document->category}) has been uploaded to your profile.",
                    'category' => 'Documents',
                    'module' => 'Documents',
                    'reference_id' => $document->id,
                    'link_url' => '/documents',
                    'created_at_utc' => now()->utc(),
                ]);
            }
        }

        return response()->json($this->toApi($document));
    }

    public function download(Request $request, int $id)
    {
        $document = DocumentMetadata::query()->find($id);
        if ($document === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $user = $request->user();
        $scope = $this->scopeEmployeeIds($user);
        $canManage = $this->canManageDocuments($user);
        if ($document->employee_id !== null) {
            if ($scope !== null && ! in_array((int) $document->employee_id, $scope, true)) {
                return response()->json(['message' => 'This action is unauthorized.'], 403);
            }
        } elseif (! $canManage && strcasecmp($document->category, 'Policy') !== 0) {
            return response()->json(['message' => 'This action is unauthorized.'], 403);
        }
        $disk = Storage::disk('local');
        if (! $disk->exists($document->stored_file_name)) {
            return response()->json(['message' => 'Stored file missing.'], 404);
        }
        $this->audit($request, 'document.downloaded', $document->id);

        return response()->download(
            $disk->path($document->stored_file_name),
            basename($document->original_file_name),
            ['Content-Type' => $document->content_type],
        );
    }

    public function verify(Request $request, int $id): JsonResponse
    {
        $isVerified = $request->input('isVerified');
        if (is_string($isVerified) && in_array(strtolower($isVerified), ['true', 'false'], true)) {
            $request->merge(['isVerified' => filter_var($isVerified, FILTER_VALIDATE_BOOLEAN)]);
        }
        $validated = $request->validate(['isVerified' => ['sometimes', 'boolean']]);
        $document = DocumentMetadata::query()->find($id);
        if ($document === null) {
            return response()->json(['message' => 'Not Found'], 404);
        }
        $document->update(['is_verified' => $validated['isVerified'] ?? true]);
        $this->audit($request, 'document.verified', $document->id, ['isVerified' => $document->is_verified]);

        return response()->json($this->toApi($document->refresh()));
    }

    private function scopeEmployeeIds(User $user): ?array
    {
        if ($this->canManageDocuments($user)
            || $this->hasPermission($user, 'employee.view_all')) {
            return null;
        }
        if ($user->employee_id === null) {
            return [];
        }

        return Employee::query()
            ->where('id', $user->employee_id)
            ->orWhere('manager_id', $user->employee_id)
            ->orWhere('team_leader_id', $user->employee_id)
            ->pluck('id')
            ->map(fn ($id): int => (int) $id)
            ->all();
    }

    private function canManageDocuments(User $user): bool
    {
        return $user->role === 'SuperAdmin' || $this->hasPermission($user, 'document.manage');
    }

    private function hasPermission(User $user, string $key): bool
    {
        return Role::query()->with('permissions')->where('code', $user->role)->first()?->permissions
            ->contains('key', $key) ?? false;
    }

    private function toApi(DocumentMetadata $document): array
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

    private function audit(Request $request, string $action, int $documentId, ?array $after = null): void
    {
        $user = $request->user();
        AuditLog::query()->create([
            'actor_user_id' => $user->id,
            'actor_email' => $user->email,
            'actor_role' => $user->role,
            'action' => $action,
            'module' => 'Documents',
            'entity_type' => 'Document',
            'entity_id' => (string) $documentId,
            'after_json' => $after === null ? null : json_encode($after, JSON_THROW_ON_ERROR),
            'ip_address' => $request->ip(),
            'user_agent' => $request->userAgent(),
            'timestamp_utc' => now(),
        ]);
    }
}
