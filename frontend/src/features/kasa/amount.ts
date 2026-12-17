/** "100", "100,5" ve "100.50" geçerlidir. "1.150" belirsiz olduğu için (1150 mi, 1,15 mi) kabul edilmez. */
export function parseAmount(text: string): number | null {
  if (!/^\d+([.,]\d{1,2})?$/.test(text.trim())) return null;
  return Number(text.trim().replace(',', '.')) || null;
}

/** 115.5 → "115,5": sunucudan gelen tutarın tutar alanındaki yazılışı. */
export function amountText(amount: number): string {
  return String(amount).replace('.', ',');
}
