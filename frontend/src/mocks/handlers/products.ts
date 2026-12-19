import { http, HttpResponse } from 'msw';
import type { AdminProduct, ProductInput, ProductResponse } from '../../features/products/productApi';
import { cleanIngredientName, type Ingredient } from '../../features/products/ingredientApi';
import { validImage } from '../../features/products/imageApi';
import { validateProduct } from '../../features/products/productValidation';
import { ErrorCodes, StaffRole } from '../../shared/contract';
import { products, staff } from '../data';
import { listCategories } from './categories';

type MockProduct = AdminProduct & Pick<ProductInput, 'bundleItems'> & { ingredients?: Ingredient[] };

// Sipariş geçmişini ve sabit deneme verisini değiştirmeden iki ekranı aynı kayıtlardan besle.
function initialProducts(): MockProduct[] {
  return products.map(product => ({
    ...product,
    description: { tr: product.id === 101 ? 'Limon ile servis edilir.' : '' },
    imageUrl: null,
    ingredients: product.id === 101 ? [{
      id: 1001, name: { tr: 'Limon', en: 'Lemon', zh: '柠檬' }, isRemovable: true, isActive: true,
    }] : [],
    isOnMenu: true,
    allergens: [],
    bundleItems: product.isBundle ? [{ productId: 302, quantity: 1 }, { productId: 201, quantity: 1 }] : undefined,
  }));
}

let records = initialProducts();

function toResponse(product: MockProduct): ProductResponse {
  const bundleItems = (product.bundleItems ?? []).map(({ productId, quantity }) => {
    const part = records.find(p => p.id === productId);
    if (!part) throw new Error('bundleItems');
    return { productId, quantity, name: part.name };
  }).sort((a, b) => a.productId - b.productId);
  return { ...product, bundleItems, ingredients: product.ingredients ?? [] };
}

export function menuProducts() {
  const byId = new Map(records.map(p => [p.id, p]));
  return records.filter(p => p.isOnMenu).map(p => {
    const parts = p.bundleItems ?? [];
    const { bundleItems } = toResponse(p);
    const isAvailable = !p.isSoldOut && parts.every(item => {
      const part = byId.get(item.productId);
      return part?.isOnMenu && !part.isSoldOut && !part.isBundle;
    });
    const ingredients = p.isBundle ? [] : (p.ingredients ?? []).filter(i => i.isActive)
      .map(({ id, name, isRemovable }) => ({ id, name, isRemovable }));
    return { ...p, bundleItems, isAvailable, ingredients };
  });
}

export function resetProducts(seed = initialProducts()) {
  records = [...seed];
}

function problem(status: number, code?: string) {
  return HttpResponse.json({ status, code }, { status });
}

function checkManager(request: Request) {
  const auth = request.headers.get('Authorization');
  const user = staff.find(person => auth === `Bearer mock-token-${person.id}`);
  if (!user && auth !== 'Bearer mock-table-token-7') return problem(401);
  if (user?.role !== StaffRole.Manager) return problem(403, ErrorCodes.ForbiddenRole);
}

function isText(value: unknown) {
  return value !== null && typeof value === 'object' && !Array.isArray(value)
    && Object.values(value).every(part => typeof part === 'string');
}

async function saveProduct(request: Request, id?: number) {
  const denied = checkManager(request);
  if (denied) return denied;

  const body = await request.json().catch(() => null) as ProductInput | null;
  const index = records.findIndex(product => product.id === id);
  if (id !== undefined && index < 0) return problem(404, ErrorCodes.NotFound);
  const current = records[index];
  if (!body || !isText(body.name) || typeof body.name.tr !== 'string'
    || (body.description !== undefined && !isText(body.description))
    || (body.isFeatured !== undefined && typeof body.isFeatured !== 'boolean')
    || (body.isBundle !== undefined && typeof body.isBundle !== 'boolean')
    || (body.allergens !== undefined && (!Array.isArray(body.allergens)
      || !body.allergens.every(item => typeof item === 'string')))
    || (body.bundleItems !== undefined && !Array.isArray(body.bundleItems))) {
    return problem(400, ErrorCodes.ValidationFailed);
  }

  const categoryId = body.categoryId === undefined ? current?.categoryId : body.categoryId;
  if (!listCategories().some(c => c.id === categoryId)) return problem(400, ErrorCodes.ValidationFailed);
  let validated;
  try {
    validated = validateProduct(body);
  } catch (error) {
    if (error instanceof RangeError) return problem(400, ErrorCodes.ValidationFailed);
    throw error;
  }

  const isBundle = body.isBundle ?? false;
  if (isBundle && current && !current.isBundle
    && records.some(p => p.bundleItems?.some(item => item.productId === current.id))) {
    return problem(400, ErrorCodes.ValidationFailed);
  }
  const items = body.bundleItems;
  if (!isBundle && items?.length) return problem(400, ErrorCodes.ValidationFailed);
  if (isBundle && (!items || items.length < 2 || items.length > 10
    || new Set(items.map(item => item?.productId)).size !== items.length
    || items.some(item => !Number.isInteger(item?.quantity) || item.quantity < 1 || item.quantity > 10
      || item.productId === id || !records.some(p => p.id === item.productId && !p.isBundle)))) {
    return problem(400, ErrorCodes.ValidationFailed);
  }

  const product: MockProduct = {
    ...validated,
    id: id ?? Math.max(0, ...records.map(item => item.id)) + 1,
    categoryId,
    description: body.description ?? { tr: '' },
    isFeatured: body.isFeatured ?? false,
    allergens: body.allergens ?? [],
    isBundle,
    bundleItems: isBundle ? items : undefined,
    imageUrl: current?.imageUrl ?? null,
    ingredients: current ? current.ingredients : [],
    isSoldOut: current?.isSoldOut ?? false,
    isOnMenu: current?.isOnMenu ?? true,
  };
  if (current) records[index] = product;
  else records.push(product);
  return HttpResponse.json(toResponse(product), { status: current ? 200 : 201 });
}

async function changeFlag(request: Request, id: number, field: 'isOnMenu' | 'isSoldOut') {
  const denied = checkManager(request);
  if (denied) return denied;
  const index = records.findIndex(p => p.id === id);
  if (index < 0) return problem(404, ErrorCodes.NotFound);
  const body = await request.json().catch(() => null);
  const value = body?.[field];
  if (typeof value !== 'boolean') return problem(400, ErrorCodes.ValidationFailed);
  records[index] = { ...records[index], [field]: value };
  return HttpResponse.json(toResponse(records[index]));
}

async function writeIngredient(request: Request, id: number, update: boolean) {
  const denied = checkManager(request);
  if (denied) return denied;
  const body: unknown = await request.json().catch(() => null);
  const invalid = () => problem(400, ErrorCodes.ValidationFailed);
  if (!body || typeof body !== 'object') return invalid();
  const raw = 'name' in body ? body.name : null;
  const name = cleanIngredientName(raw);
  const removable = 'isRemovable' in body ? body.isRemovable : null;
  const active = update && 'isActive' in body ? body.isActive : null;
  if (!name && (!update || raw != null)) return invalid();
  if (!name && active == null && removable == null) return invalid();
  if (active != null && typeof active !== 'boolean') return invalid();
  if (removable != null && typeof removable !== 'boolean') return invalid();
  const index = records.findIndex(p => update ? p.ingredients?.some(item => item.id === id) : p.id === id);
  if (index < 0) return problem(404, ErrorCodes.NotFound);
  const product = records[index];
  if (!update && product.isBundle) return invalid();
  const items = product.ingredients ?? [];
  const previous = update ? items.find(i => i.id === id) : undefined;
  const nextName = name ?? previous?.name;
  if (!nextName) return invalid();
  const nextId = update ? id : Math.max(0, ...records.flatMap(p => p.ingredients?.map(i => i.id) ?? [])) + 1;
  const item = {
    id: nextId, name: nextName, isActive: active ?? previous?.isActive ?? true,
    isRemovable: removable ?? previous?.isRemovable ?? true,
  };
  const ingredients = update ? items.map(i => i.id === id ? item : i) : [...items, item];
  records[index] = { ...product, ingredients };
  return HttpResponse.json({ ...item, productId: product.id }, { status: update ? 200 : 201 });
}

export const productHandlers = [
  http.post('/api/products/:id/ingredients', ({ request, params }) => writeIngredient(request, Number(params.id), false)),
  http.put('/api/ingredients/:id', ({ request, params }) => writeIngredient(request, Number(params.id), true)),
  http.post('/api/products/:id/image', async ({ params, request }) => {
    const denied = checkManager(request);
    if (denied) return denied;
    const form = await request.formData().catch(() => null);
    const file = form?.get('file');
    if (!file || typeof file === 'string' || !validImage(file)) return problem(400, ErrorCodes.ValidationFailed);
    const bytes = new Uint8Array(await file.arrayBuffer());
    let binary = '';
    for (let i = 0; i < bytes.length; i += 8192) binary += String.fromCharCode(...bytes.subarray(i, i + 8192));
    const imageUrl = `data:${file.type};base64,${btoa(binary)}`;
    const index = records.findIndex(p => p.id === Number(params.id));
    if (index < 0) return problem(404, ErrorCodes.NotFound);
    records[index] = { ...records[index], imageUrl };
    return HttpResponse.json({ imageUrl });
  }),
  http.patch('/api/products/:id/sold-out', ({ request, params }) => changeFlag(request, Number(params.id), 'isSoldOut')),
  http.patch('/api/products/:id/menu', ({ request, params }) => changeFlag(request, Number(params.id), 'isOnMenu')),
  http.get('/api/products', ({ request }) => checkManager(request) ?? HttpResponse.json(records.map(toResponse))),
  http.post('/api/products', ({ request }) => saveProduct(request)),
  http.put('/api/products/:id', ({ request, params }) => saveProduct(request, Number(params.id))),
];
