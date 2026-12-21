import { businessDay, formatDay, isReportDay } from './day';

describe('İş günü (Bölüm 1)', () => {
  it.each([
    ['05.00', '2026-12-06T02:00:00Z', '2026-12-06'],
    ['04.59', '2026-12-06T01:59:00Z', '2026-12-05'],
    ['gece yarısından sonra', '2026-12-05T22:30:00Z', '2026-12-05'],
    ['yılbaşı gecesi', '2027-01-01T00:30:00Z', '2026-12-31'],
  ])('B1 · İş günü 05.00\'te değişir: %s', (_name, now, day) => {
    // Verilen: İstanbul saatiyle bir an
    // Ne zaman: iş günü sorulur
    const result = businessDay(new Date(now));

    // O zaman
    expect(result).toBe(day);
  });

  it.each([
    ['bugün', '2026-12-17', true],
    ['geçmiş gün', '2026-12-05', true],
    ['yarın', '2026-12-18', false],
    ['takvimde olmayan gün', '2026-02-30', false],
    ['boş', '', false],
    ['tarih olmayan yazı', 'dün', false],
  ])('B5.4 · Rapor günü olabilir mi: %s', (_name, text, expected) => {
    // Verilen: bugünün iş günü 17 Aralık
    // Ne zaman: gün denetlenir
    const result = isReportDay(text, '2026-12-17');

    // O zaman
    expect(result).toBe(expected);
  });

  it('B1 · Gün, gün.ay.yıl olarak yazılır', () => {
    // Verilen: 5 Aralık
    // Ne zaman: ekrana yazılır
    const result = formatDay('2026-12-05');

    // O zaman
    expect(result).toBe('05.12.2026');
  });
});
