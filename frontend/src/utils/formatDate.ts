export function getTodayIsoDate(): string {
  return new Date().toISOString().slice(0, 10);
}

export function getTomorrowIsoDate(): string {
  return new Date(Date.now() + 86400000).toISOString().slice(0, 10);
}

export function formatCurrency(amount: number): string {
  return new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD',
    maximumFractionDigits: 0,
  }).format(amount);
}

