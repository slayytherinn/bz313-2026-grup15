import { pickLocalized } from './localized';

describe('Çok dilli metin', () => {
  const lentil = { tr: 'Mercimek Çorbası', en: 'Lentil Soup', zh: '扁豆汤' };

  it('H12 AC1 · Seçilen dilde çeviri varsa o dil gösterilir', () => {
    expect(pickLocalized(lentil, 'en')).toBe('Lentil Soup');
  });

  it('H12 AC2 · Seçilen dilde çeviri yoksa Türkçe gösterilir', () => {
    expect(pickLocalized({ tr: 'Mantı', en: '' }, 'en')).toBe('Mantı');
    expect(pickLocalized({ tr: 'Mantı' }, 'zh')).toBe('Mantı');
  });
});
