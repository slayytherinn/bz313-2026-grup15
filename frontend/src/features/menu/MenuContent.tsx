import { useParams } from 'react-router-dom';
import type { OrderRequest } from './orderApi';
import { useCustomerOrder } from './useCustomerOrder';
import { useAvailability } from '../products/useAvailability';
import { Cart } from './Cart';
import { addToCart, cartKey, lineKey, removableIngredients, validRemoval, type CartItem } from './cartUtils';
import { useEffect, useRef, useState } from 'react';
import { useTranslation } from 'react-i18next';
import type { LocalizedText } from '../../shared/i18n/localized';
import { isLanguage } from '../../shared/i18n/setup';
import { isApiError } from '../../shared/api/problem';
import {
  getMenu,
  type MenuResponse,
  type MenuProduct,
} from './menuApi';
import './MenuContent.css';
import './translations';

export function MenuContent() {
  const { t, i18n } = useTranslation('menu');

  const { qrKey } = useParams();
  const draftKey = 'kroren.orderDraft.' + qrKey;
  const [initialNote, setInitialNote] = useState('');
  const [menu, setMenu] = useState<MenuResponse | null>(null);
  const [error, setError] = useState('');
  const [cart, setCart] = useState<CartItem[]>([]);
  const [choices, setChoices] = useState<Record<number, number[]>>({});
  const [draftWarning, setDraftWarning] = useState(false);
  const [locked, setLocked] = useState(false);
  const { order, onOrderChange, changed, reconnect } = useCustomerOrder(locked);
  const revision = useAvailability(locked, { changed, reconnect });
  const loadedDraft = useRef<string | null>(null);
  const lang = isLanguage(i18n.language) ? i18n.language : 'tr';

  function saveDraft(request: OrderRequest) {
    try {
      sessionStorage.setItem(draftKey, JSON.stringify(request));
    } catch {
      // Tarayıcı depolamayı engellese de oturum hatası gösterilir.
    }
  }

  function localized(text: LocalizedText) {
    return text[lang]?.trim() || text.tr;
  }

  function formatPrice(price: number) {
    const locale = lang === 'tr' ? 'tr-TR'
      : lang === 'zh' ? 'zh-CN' : 'en-US';

    return new Intl.NumberFormat(locale, {
      minimumFractionDigits: 2,
      maximumFractionDigits: 2,
    }).format(price) + ' TL';
  }

  useEffect(() => {
    const controller = new AbortController();
    let active = true;

    getMenu(controller.signal)
      .then((result) => {
        if (!active) return;
        setMenu(result);
        setError('');
        if (loadedDraft.current === draftKey) {
          const products = new Map(result.categories.flatMap(c => c.products).map(p => [p.id, p]));
          setCart(current => current.map(item => ({
            ...item, product: products.get(item.product.id) ?? { ...item.product, isAvailable: false },
          })));
          return;
        }
        loadedDraft.current = draftKey;
        // 401 sonrası yalnız aynı masanın güncel menüsünden geri yükle.
        try {
          const raw = sessionStorage.getItem(draftKey);
          if (!raw) return;
          sessionStorage.removeItem(draftKey);
          const draft: OrderRequest = JSON.parse(raw);
          const products = result.categories.flatMap((category) => category.products);
          let restored: CartItem[] = [];
          for (const item of draft.items) {
            const product = products.find((p) => p.id === item.productId);
            if (!product?.isAvailable || !Number.isInteger(item.quantity)) continue;
            if (!validRemoval(product, item.removedIngredientIds)) {
              setDraftWarning(true);
              continue;
            }
            for (let i = 0; i < Math.min(item.quantity, 20); i++) {
              restored = addToCart(restored, product, item.removedIngredientIds);
            }
          }
          setCart(restored);
          if (typeof draft.customerNote === 'string') {
            setInitialNote(draft.customerNote.slice(0, 200));
          }
        } catch {
          // Geçersiz taslak menünün açılmasını engellemez.
        }
      })
      .catch((err: unknown) => {
        if (!active) return;

        if (loadedDraft.current === draftKey && !(isApiError(err) && err.status === 401)) return;
        setError(
          isApiError(err) && err.status === 401
            ? 'sessionExpired'
            : 'connectionError'
        );
      });

    return () => {
      active = false;
      controller.abort();
    };
  }, [draftKey, revision]);

  if (error) return <p role="alert">{t(error)}</p>;
  if (!menu) return <p role="status">{t('loading')}</p>;

  // Ürünü olmayan kategori gösterilmez; tükenen ürünler listede kalır, kategorileri görünür.
  const categories = menu.categories
    .filter((category) => category.products.length > 0)
    .sort((a, b) => a.sortOrder - b.sortOrder);

  const featured = categories
    .flatMap((category) => category.products)
    .filter((product) => product.isFeatured);

  function renderProduct(product: MenuProduct) {
    const ingredients = removableIngredients(product);
    const ids = ingredients.filter(i => choices[product.id]?.includes(i.id)).map(i => i.id);
    const key = lineKey(product.id, ids);
    const item = cart.find(row => cartKey(row) === key);
    const atLimit = item ? item.quantity >= 20 : cart.length >= 30;
    return (
      <article key={product.id} className="menu-card">
        {product.imageUrl && (
          <img
            src={product.imageUrl}
            alt={localized(product.name)}
            loading="lazy"
          />
        )}

        <h3>{localized(product.name)}</h3>

        {localized(product.description) && (
          <p>{localized(product.description)}</p>
        )}

        {!!product.allergens?.length && <p>{t('allergens')} · {product.allergens.join(', ')}</p>}
        {product.isBundle && (
          <ul>
            {product.bundleItems.map((item) => (
              <li key={item.productId}>
                {item.quantity} × {localized(item.name)}
              </li>
            ))}
          </ul>
        )}

        <strong className="menu-price num">
          {formatPrice(product.price)}
        </strong>

        {!product.isAvailable && (
          <span className="menu-sold-out">
            {t('soldOut')}
          </span>
        )}
        {ingredients.length > 0 && (
          <fieldset className="menu-ingredients" disabled={locked || !product.isAvailable}>
            <legend>{t('omitIngredients')}</legend>
            {ingredients.map(i => (
              <label key={i.id}>
                <input type="checkbox" checked={ids.includes(i.id)} onChange={event => {
                  const next = event.target.checked ? [...ids, i.id] : ids.filter(id => id !== i.id);
                  setChoices(prev => ({ ...prev, [product.id]: next }));
                }} />
                {localized(i.name)}
              </label>
            ))}
          </fieldset>
        )}
        <button
          type="button"
          className="menu-add"
          disabled={!product.isAvailable || locked || atLimit}
          aria-label={t('addProduct', { name: localized(product.name) })}
          onClick={() => {
            setCart(prev => addToCart(prev, product, ids));
            setChoices(prev => ({ ...prev, [product.id]: [] }));
          }}
        >
          {t('addToCart')}
        </button>
      </article>
    );
  }

  if (!order && !cart.length && !categories.some((category) => category.products.length)) {
    return <p>{t('emptyMenu')}</p>;
  }

  return (
    <div className="menu-content">
      {featured.length > 0 && (
        <section>
          <h2>{t('featured')}</h2>
          <div className="menu-grid">
            {featured.map(renderProduct)}
          </div>
        </section>
      )}

      {categories.map((category) => (
        <section key={category.id}>
          <h2>{localized(category.name)}</h2>
          <div className="menu-grid">
            {category.products.map(renderProduct)}
          </div>
        </section>
      ))}
      {draftWarning && !order && <p role="alert">{t('draftIngredientError')}</p>}
      <Cart
        order={order}
        onOrderChange={onOrderChange}
        initialNote={initialNote}
        onSessionExpired={saveDraft}
        cart={cart}
        setCart={setCart}
        locked={locked}
        setLocked={setLocked}
      />
    </div>
  );
}
