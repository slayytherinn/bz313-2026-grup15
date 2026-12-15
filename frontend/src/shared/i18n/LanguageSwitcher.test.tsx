import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { LanguageSwitcher } from './LanguageSwitcher';
import i18n, { changeLanguage } from './setup';

describe('Dil seçici (H12)', () => {
  afterEach(() => changeLanguage('tr'));

  it('H12 · Üç dil düğmesi gösterilir, seçili dil işaretlidir', () => {
    // Verilen: dil Türkçe
    // Ne zaman: dil seçici gösterilir
    render(<LanguageSwitcher />);

    // O zaman: üç dil de vardır, yalnızca TR işaretlidir
    expect(screen.getByRole('group', { name: 'Dil' })).toBeInTheDocument();
    expect(screen.getByRole('button', { name: 'TR' })).toHaveAttribute('aria-pressed', 'true');
    expect(screen.getByRole('button', { name: 'EN' })).toHaveAttribute('aria-pressed', 'false');
    expect(screen.getByRole('button', { name: '中文' })).toHaveAttribute('aria-pressed', 'false');
  });

  it('H12 · Bir dile basılınca arayüz dili değişir ve seçim saklanır', async () => {
    // Verilen: arayüz Türkçe
    render(<LanguageSwitcher />);

    // Ne zaman: 中文 düğmesine basılır
    await userEvent.setup().click(screen.getByRole('button', { name: '中文' }));

    // O zaman: dil Çince olur, düğme işaretlenir, seçim bir sonraki açılış için saklanır
    expect(i18n.language).toBe('zh');
    expect(screen.getByRole('button', { name: '中文' })).toHaveAttribute('aria-pressed', 'true');
    expect(localStorage.getItem('kroren.lang')).toBe('zh');
  });
});
