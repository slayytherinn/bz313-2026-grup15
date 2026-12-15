import { pickLocalized } from './localized';

describe('Çok dilli metin', () => {
  const lentil = { tr: 'Mercimek Çorbası', en: 'Lentil Soup', zh: '扁豆汤' };

  it('H12 AC1 · Seçilen dilde çeviri varsa o dil gösterilir', () => {
    // Verilen: üç dilde adı olan bir ürün
    // Ne zaman: dil İngilizce seçilir
    // O zaman: İngilizce adı gösterilir
    expect(pickLocalized(lentil, 'en')).toBe('Lentil Soup');
  });

  it('H12 AC2 · Seçilen dilde çeviri yoksa Türkçe gösterilir', () => {
    // Verilen: çevirisi boş ya da hiç olmayan bir ürün
    // Ne zaman: dil İngilizce ya da Çince seçilir
    // O zaman: Türkçe adı gösterilir
    expect(pickLocalized({ tr: 'Mantı', en: '' }, 'en')).toBe('Mantı');
    expect(pickLocalized({ tr: 'Mantı' }, 'zh')).toBe('Mantı');
  });
});
