// Ekranda gösterim biçimleri (docs/CONTRACT.md Bölüm 1).
// Ön yüz tutar HESAPLAMAZ; yalnızca sunucudan gelen tutarı biçimlendirir.

const TIME_ZONE = 'Europe/Istanbul';

/** 215 → "215,00 TL" */
export function formatMoney(amount: number): string {
  return `${new Intl.NumberFormat('tr-TR', {
    minimumFractionDigits: 2,
    maximumFractionDigits: 2,
  }).format(amount)} TL`;
}

/** 42 → "#0042" (sipariş numarası yalnızca ekranda bu biçimdedir). */
export function formatOrderNo(id: number): string {
  return `#${String(id).padStart(4, '0')}`;
}

/** "2026-12-05T16:42:00Z" → "19.42" (İstanbul saati). */
export function formatTime(isoUtc: string): string {
  const parts = new Intl.DateTimeFormat('tr-TR', {
    hour: '2-digit',
    minute: '2-digit',
    hour12: false,
    timeZone: TIME_ZONE,
  }).formatToParts(new Date(isoUtc));
  const hour = parts.find((p) => p.type === 'hour')?.value ?? '00';
  const minute = parts.find((p) => p.type === 'minute')?.value ?? '00';
  return `${hour}.${minute}`;
}
