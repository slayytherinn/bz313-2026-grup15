// Çizilirken hata veren personel sayfasının yerine uyarı gösterir. Yoksa React bütün uygulamayı kaldırır:
// ekran boşalır, menü de gittiği için geri dönülemez.

import { Component, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { Link } from 'react-router-dom';
import { AREA_PATHS, type StaffArea } from './access';

interface Props {
  area: StaffArea | null;
  /** Değişince (başka sayfa ya da başka gün) uyarı kalkar. */
  address: string;
  children: ReactNode;
}

export class PageErrorBoundary extends Component<Props, { failed: boolean }> {
  state = { failed: false };

  static getDerivedStateFromError() {
    return { failed: true };
  }

  componentDidUpdate(previous: Props) {
    if (this.state.failed && previous.address !== this.props.address) this.setState({ failed: false });
  }

  render() {
    if (!this.state.failed) return this.props.children;
    return <PageError area={this.props.area} onRetry={() => this.setState({ failed: false })} />;
  }
}

function PageError({ area, onRetry }: { area: StaffArea | null; onRetry: () => void }) {
  const { t } = useTranslation('auth');
  return (
    <section className="auth-denied" role="alert">
      <h1>{t('pageError.title')}</h1>
      <p>{t('pageError.message')}</p>
      <button type="button" className="auth-secondary" onClick={onRetry}>{t('pageError.retry')}</button>
      {area && <p><Link className="staff-bar__link" to={AREA_PATHS[area]}>{t(`denied.back.${area}`)}</Link></p>}
    </section>
  );
}
