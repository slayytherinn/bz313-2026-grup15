// İş günü (docs/CONTRACT.md Bölüm 1): İstanbul saatiyle 05.00'te başlar, ertesi gün 05.00'te biter.

const DAY_START_HOURS = 5;

/** Verilen anın iş günü: 6 Aralık 04.59 → "2026-12-05". */
export function businessDay(now: Date): string {
  const shifted = new Date(now.getTime() - DAY_START_HOURS * 60 * 60 * 1000);
  // en-CA biçimi YYYY-AA-GG'dir.
  return new Intl.DateTimeFormat('en-CA', {
    year: 'numeric', month: '2-digit', day: '2-digit', timeZone: 'Europe/Istanbul',
  }).format(shifted);
}

/** Takvimde var olan ve bugünün iş gününden ileride olmayan gün mü. */
export function isReportDay(text: string, today: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(text) || text > today) return false;
  const date = new Date(`${text}T00:00:00Z`);
  return !Number.isNaN(date.getTime()) && date.toISOString().startsWith(text);
}

/** "2026-12-05" → "05.12.2026" */
export function formatDay(day: string): string {
  return day.split('-').reverse().join('.');
}
