import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { actionError } from './ProductActions';
import { uploadImage, validImage } from './imageApi';

interface Props {
  id: number;
  name: string;
  imageUrl: string | null;
  disabled: boolean;
  refresh: () => void;
  onBusy?: (value: boolean) => void;
}

export function ProductImage({ id, name, imageUrl, disabled, refresh, onBusy }: Props) {
  const { t } = useTranslation('products');
  const [file, setFile] = useState<File>();
  const [preview, setPreview] = useState('');
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const busy = useRef(false);
  useEffect(() => {
    if (!file) return;
    const reader = new FileReader();
    reader.onload = () => setPreview(String(reader.result));
    reader.onerror = () => setError('invalidImage');
    reader.readAsDataURL(file);
    return () => reader.abort();
  }, [file]);

  function select(next?: File) {
    const invalid = next && !validImage(next);
    setError(invalid ? 'invalidImage' : '');
    setFile(invalid ? undefined : next);
    setPreview('');
  }

  async function save() {
    if (!file || busy.current) return;
    busy.current = true;
    setSaving(true);
    onBusy?.(true);
    setError('');
    try {
      await uploadImage(id, file);
      refresh();
    } catch (err) {
      setError(actionError(err));
      busy.current = false;
      setSaving(false);
      onBusy?.(false);
    }
  }

  return (
    <div className="product-image">
      {(preview || imageUrl) && <img src={preview || imageUrl || undefined} width="80" height="64" alt={name} />}
      <label>{t('image')}
        <input aria-label={t('image') + ' · ' + name} type="file" accept="image/jpeg,image/png"
          disabled={disabled || saving} onChange={event => {
            select(event.target.files?.[0]);
            event.target.value = '';
          }} />
      </label>
      {file && <>
        <button type="button" disabled={disabled || saving || !preview} onClick={save}>{t(saving ? 'saving' : 'upload')}</button>
        <button type="button" disabled={saving} onClick={() => select()}>{t('cancel')}</button>
      </>}
      {error && <p role="alert">{t(error)}</p>}
    </div>
  );
}
