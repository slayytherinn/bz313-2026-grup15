import { useTranslation } from 'react-i18next';

/** Canlı bağlantının durumu; ilk bağlantının sonucu belli olana kadar (null) boştur. */
export function ConnectionBadge({ online }: { online: boolean | null }) {
  const { t } = useTranslation('kasa');
  return (
    <p className={`connection connection--${online ? 'online' : 'reconnecting'}`} role="status">
      {online !== null && t(online ? 'online' : 'reconnecting')}
    </p>
  );
}
