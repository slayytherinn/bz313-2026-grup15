import { formatMoney, formatOrderNo, formatTime } from './format';

describe('Gösterim biçimleri (docs/CONTRACT.md Bölüm 1)', () => {
  it('Tutar Türkçe biçimde ve iki ondalıkla gösterilir', () => {
    expect(formatMoney(215)).toBe('215,00 TL');
    expect(formatMoney(1440.5)).toBe('1.440,50 TL');
  });

  it('Sipariş numarası # ve dört haneyle gösterilir', () => {
    expect(formatOrderNo(42)).toBe('#0042');
  });

  it('UTC saat İstanbul saatine çevrilir', () => {
    expect(formatTime('2026-12-05T16:42:00Z')).toBe('19.42');
  });
});
