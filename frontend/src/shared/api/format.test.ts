import { formatMoney, formatOrderNo, formatTime } from './format';

describe('Gösterim biçimleri (docs/CONTRACT.md Bölüm 1)', () => {
  it('Sözleşme B1 · Tutar Türkçe biçimde ve iki ondalıkla gösterilir', () => {
    // Verilen: kuruşsuz ve binlik tutarlar
    // Ne zaman: ekran için biçimlenir
    // O zaman: virgüllü, iki ondalıklı ve TL'lidir
    expect(formatMoney(215)).toBe('215,00 TL');
    expect(formatMoney(1440.5)).toBe('1.440,50 TL');
  });

  it('Sözleşme B1 · Sipariş numarası # ve dört haneyle gösterilir', () => {
    // Verilen: 42 numaralı sipariş
    // Ne zaman: ekran için biçimlenir
    // O zaman: dört haneye tamamlanır
    expect(formatOrderNo(42)).toBe('#0042');
  });

  it('Sözleşme B1 · UTC saat İstanbul saatine çevrilir', () => {
    // Verilen: UTC 16:42
    // Ne zaman: ekran için biçimlenir
    // O zaman: İstanbul saati yazar
    expect(formatTime('2026-12-05T16:42:00Z')).toBe('19.42');
  });
});
