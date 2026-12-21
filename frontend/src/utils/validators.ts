import type { CreateLeaveFormValues } from '../types/leave.types';

export function validateLeaveDates(form: CreateLeaveFormValues): string | null {
  if (form.endDate < form.startDate) {
    return 'End date cannot be earlier than start date.';
  }
  if (!form.reason.trim()) {
    return 'Please provide a reason for the leave request.';
  }
  return null;
}

export function isValidEmail(email: string): boolean {
  return /^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(email.trim());
}

