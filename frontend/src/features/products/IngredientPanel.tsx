import { useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { pickLocalized } from '../../shared/i18n/localized';
import { LANGUAGES } from '../../shared/i18n/setup';
import { actionError } from './ProductActions';
import { saveIngredient, type Ingredient, type IngredientInput } from './ingredientApi';

interface Props {
  productId: number;
  items: Ingredient[];
  onClose: () => void;
  onSaved: () => void;
}

export function IngredientPanel({ productId, items, onClose, onSaved }: Props) {
  const { t, i18n } = useTranslation('products');
  const [selected, setSelected] = useState<Ingredient>();
  const [error, setError] = useState('');
  const [saving, setSaving] = useState(false);
  const busy = useRef(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (busy.current) return;
    const data = new FormData(event.currentTarget);
    const read = (key: string) => String(data.get(key) ?? '').trim();
    const name = { tr: read('tr'), en: read('en'), zh: read('zh') };
    const input: Partial<IngredientInput> = {};
    if (!selected || LANGUAGES.some(lang => name[lang] !== (selected.name[lang] ?? ''))) {
      input.name = name;
    }
    const removable = data.has('removable');
    if (!selected || removable !== selected.isRemovable) input.isRemovable = removable;
    if (selected && data.has('active') !== selected.isActive) input.isActive = data.has('active');
    if (!Object.keys(input).length) {
      setError('noIngredientChanges');
      return;
    }
    busy.current = true;
    setSaving(true);
    setError('');
    try {
      await saveIngredient(productId, input, selected?.id);
      onSaved();
    } catch (err) {
      setError(err instanceof RangeError ? 'ingredientName' : actionError(err));
      busy.current = false;
      setSaving(false);
    }
  }

  return (
    <form className="product-create" onSubmit={submit} noValidate>
      <fieldset disabled={saving} key={selected?.id ?? 'new'}>
        <legend>{t('ingredients')}</legend>
        {[undefined, ...items].map(item => (
          <button type="button" key={item?.id ?? 'new'} aria-pressed={selected === item}
            onClick={() => { setSelected(item); setError(''); }}>
            {item ? pickLocalized(item.name, i18n.language) : t('newIngredient')}
            {item && !item.isActive && ' · ' + t('inactive')}
          </button>
        ))}
        <div className="product-fields">
          {LANGUAGES.map(lang => (
            <label key={lang}>{t('ingredient')} ({lang.toUpperCase()})
              <input name={lang} lang={lang} maxLength={100} required={lang === 'tr'} defaultValue={selected?.name[lang]} />
            </label>
          ))}
        </div>
        {selected && (
          <label><input type="checkbox" name="active" defaultChecked={selected.isActive} />{t('active')}</label>
        )}
        <label><input type="checkbox" name="removable" defaultChecked={selected?.isRemovable} />{t('removable')}</label>
        {error && <p role="alert">{t(error)}</p>}
        <div>
          <button className="product-add" type="submit">{t(saving ? 'saving' : 'save')}</button>
          <button type="button" onClick={onClose}>{t('cancel')}</button>
        </div>
      </fieldset>
    </form>
  );
}
