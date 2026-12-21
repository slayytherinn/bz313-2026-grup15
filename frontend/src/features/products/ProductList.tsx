import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { formatMoney } from '../../shared/api/format';
import { LanguageSwitcher } from '../../shared/i18n/LanguageSwitcher';
import { pickLocalized } from '../../shared/i18n/localized';
import { registerTranslations } from '../../shared/i18n/setup';
import { getCategories, type Category } from '../categories/categoryApi';
import { useAvailability } from './useAvailability';
import { getProducts } from './productApi';
import { IngredientPanel } from './IngredientPanel';
import { ProductImage } from './ProductImage';
import { ProductActions } from './ProductActions';
import { ProductForm } from './ProductForm';
import { parseProductList, type EditableProduct } from './parseProductList';
import tr from './i18n/tr.json';
import en from './i18n/en.json';
import zh from './i18n/zh.json';
import './ProductList.css';

registerTranslations('products', { tr, en, zh });

export function ProductList({ staff = false }: { staff?: boolean }) {
  const [categories, setCategories] = useState<Category[]>([]);
  const { t, i18n } = useTranslation('products');
  const [rows, setRows] = useState<ReturnType<typeof parseProductList> | 'error'>();
  const [category, setCategory] = useState<number>();
  const [attempt, setAttempt] = useState(0);
  const [form, setForm] = useState<'create' | EditableProduct>();
  const [saved, setSaved] = useState(false);
  const [ingredientId, setIngredientId] = useState<number>();
  const [busy, setBusy] = useState(false);
  const editing = !!form || ingredientId !== undefined || busy;
  const revision = useAvailability(editing);

  function refresh() {
    setBusy(false);
    setRows(undefined);
    setAttempt(n => n + 1);
  }

  function updated() {
    setSaved(false);
    refresh();
  }

  useEffect(() => {
    const controller = new AbortController();
    const { signal } = controller;
    Promise.all([getProducts(signal).then(parseProductList), getCategories(signal)]).then(([data, options]) => {
      if (signal.aborted) return;
      if (options.some(c => !Number.isInteger(c.id) || typeof c.name?.tr !== 'string'
        || !Object.values(c.name).every(value => typeof value === 'string'))) throw new Error('category');
      setCategories(options);
      setCategory(id => options.some(c => c.id === id) ? id : undefined);
      setRows(data);
    }).catch(() => {
      if (!signal.aborted) setRows('error');
    });
    return () => controller.abort();
  }, [attempt, revision]);

  const products = Array.isArray(rows) ? rows : [];
  const ids = categories.map(c => c.id);
  const visible = products.filter(p => category === undefined || p.categoryId === category);
  const label = (id: number) => {
    const option = categories.find(c => c.id === id);
    return option ? pickLocalized(option.name, i18n.language) : t('category', { id });
  };
  return (
    <section className="product-list" aria-label={t('title')}>
      <header><h1>{t('title')}</h1>{!staff && <LanguageSwitcher />}</header>
      {saved && <p role="status">{t('saved')}</p>}
      {form ? <ProductForm categories={categories} category={category} products={products}
        product={form === 'create' ? undefined : form}
        onCancel={() => setForm(undefined)} onSaved={() => {
          setForm(undefined);
          setCategory(undefined);
          setSaved(true);
          refresh();
        }} /> : Array.isArray(rows) && categories.length > 0 && (
        <button type="button" className="product-add" disabled={editing} onClick={() => {
          setSaved(false);
          setForm('create');
        }}>{t('add')}</button>
      )}
      {rows === undefined ? <p role="status">{t('loading')}</p>
        : rows === 'error' ? <div role="alert">
          {t('error')} <button type="button" onClick={refresh}>{t('retry')}</button>
        </div>
        : !rows.length ? <><p role="status">{t('empty')}</p>{!categories.length && <p>{t('noCategories')}</p>}</>
        : <div className="product-layout">
          <div role="group" aria-label={t('categories')}>
            {[undefined, ...ids].map(id => (
              <button type="button" key={id ?? 'all'} disabled={editing} aria-pressed={category === id}
                onClick={() => setCategory(id)}>
                {id === undefined ? t('all') : label(id)}
                <span>{id === undefined ? products.length : products.filter(p => p.categoryId === id).length}</span>
              </button>
            ))}
          </div>
          {!visible.length && <p role="status">{t('empty')}</p>}
          <ul aria-label={t('title')} aria-live="polite" hidden={!visible.length}>
            {visible.map(p => (
              <li key={p.id}>
                <div><strong>{pickLocalized(p.name, i18n.language)}</strong><small>{label(p.categoryId)}</small></div>
                <b>{formatMoney(p.price)}</b>
                <div className="product-state">
                  {!p.isOnMenu && <span>{t('hidden')}</span>}
                  {p.isSoldOut ? <span className="sold">{t('sold')}</span>
                    : p.isOnMenu && <span>{t(p.unavailable ? 'unavailable' : 'available')}</span>}
                  <ProductActions product={p} name={pickLocalized(p.name, i18n.language)}
                    disabled={editing} onBusy={setBusy} refresh={updated} />
                  {!p.parts.length && p.ingredients && (
                    <button type="button" disabled={editing} aria-label={t('ingredients') + ' · ' + pickLocalized(p.name, i18n.language)}
                      onClick={() => { setSaved(false); setIngredientId(p.id); }}>{t('ingredients')}</button>
                  )}
                  <button type="button" disabled={editing}
                    aria-label={t('editName', { name: pickLocalized(p.name, i18n.language) })}
                    onClick={() => { setSaved(false); setForm(p); }}>{t('edit')}</button>
                </div>
                <ProductImage id={p.id} imageUrl={p.imageUrl} name={pickLocalized(p.name, i18n.language)}
                  disabled={editing} onBusy={setBusy} refresh={updated} />
                {ingredientId === p.id && p.ingredients && (
                  <IngredientPanel productId={p.id} items={p.ingredients} onClose={() => setIngredientId(undefined)}
                    onSaved={() => { setIngredientId(undefined); setSaved(true); refresh(); }} />
                )}
              </li>
            ))}
          </ul>
        </div>}
    </section>
  );
}
