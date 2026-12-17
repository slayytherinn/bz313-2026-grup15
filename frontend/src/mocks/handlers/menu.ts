import { http, HttpResponse } from 'msw';
import { TABLE_7_QR_KEY } from '../data';
import { listCategories } from './categories';
import { menuProducts } from './products';
import type { OrderRequest } from '../../features/menu/orderApi';
import { OrderStatus, type Order } from '../../shared/contract';

const sentOrders = new Map<string, Order>();
let nextItemId = 5003;
let nextOrderId = 43;

export const menuHandlers = [
  http.post('/api/public/sessions', async ({ request }) => {
    const { qrKey } = (await request.json()) as {
      qrKey: string;
    };

    if (qrKey !== TABLE_7_QR_KEY) {
      return HttpResponse.json(
        {
          status: 404,
          title: 'Masa bulunamadı.',
          code: 'TABLE_NOT_FOUND',
        },
        { status: 404 }
      );
    }

    return HttpResponse.json({
      tableSessionToken: 'mock-table-token-7',
      tableId: 7,
      tableNo: 7,
      expiresAt: new Date(
        Date.now() + 3 * 60 * 60 * 1000
      ).toISOString(),
    });
  }),

  http.get('/api/public/menu', ({ request }) => {
    if (
      request.headers.get('Authorization') !==
      'Bearer mock-table-token-7'
    ) {
      return HttpResponse.json(
        {
          status: 401,
          code: 'TABLE_SESSION_REQUIRED',
        },
        { status: 401 }
      );
    }

    const products = menuProducts();
    return HttpResponse.json({
      categories: listCategories().map((category) => ({
        ...category,
        products: products
          .filter((product) => product.categoryId === category.id)
          .map((product) => ({
            id: product.id,
            name: product.name,
            price: product.price,
            description: product.description,
            imageUrl: product.imageUrl,
            isAvailable: product.isAvailable,
            isFeatured: product.isFeatured,
            isBundle: product.isBundle,
            bundleItems: product.bundleItems,
            allergens: product.allergens,
            ingredients: product.ingredients,
          })),
      })),
    });
  }),

  http.post('/api/public/orders', async ({ request }) => {
    if (
      request.headers.get('Authorization') !==
      'Bearer mock-table-token-7'
    ) {
      return HttpResponse.json(
        { code: 'TABLE_SESSION_REQUIRED' },
        { status: 401 }
      );
    }

    const key = request.headers.get('Idempotency-Key');

    if (!key) {
      return HttpResponse.json(
        { code: 'VALIDATION_FAILED' },
        { status: 400 }
      );
    }

    const previousOrder = sentOrders.get(key);

    if (previousOrder) {
      return HttpResponse.json(previousOrder, { status: 201 });
    }

    const body = (await request.json()) as OrderRequest;

    if (!body.items.length) {
      return HttpResponse.json(
        { code: 'EMPTY_CART' },
        { status: 400 }
      );
    }

    if (
      body.items.length > 30 ||
      body.customerNote.length > 200 ||
      body.items.some((item) =>
        !Number.isInteger(item.quantity) ||
        item.quantity < 1 ||
        item.quantity > 20
      )
    ) {
      return HttpResponse.json(
        { code: 'VALIDATION_FAILED' },
        { status: 400 }
      );
    }

    const billId = 310;
    const items: Order['items'] = [];
    let totalCents = 0;

    const products = menuProducts();
    for (const item of body.items) {
      const product = products.find(
        (p) => p.id === item.productId
      );

      if (!product?.isAvailable) {
        return HttpResponse.json(
          { code: 'PRODUCT_UNAVAILABLE' },
          { status: 409 }
        );
      }

      const removedIngredients = product.ingredients
        .filter(i => i.isRemovable && item.removedIngredientIds.includes(i.id))
        .map(({ id, name }) => ({ id, name }));
      if (removedIngredients.length !== item.removedIngredientIds.length) {
        return HttpResponse.json(
          { code: 'INGREDIENT_NOT_REMOVABLE' },
          { status: 409 }
        );
      }

      const lineCents = Math.round(product.price * 100) * item.quantity;
      totalCents += lineCents;
      items.push({
        id: nextItemId++,
        productId: product.id,
        productName: product.name,
        billId,
        unitPrice: product.price,
        quantity: item.quantity,
        lineTotal: lineCents / 100,
        isCancelled: false,
        removedIngredients,
      });
    }

    const order: Order = {
      id: nextOrderId++,
      tableNo: 7,
      billId,
      status: OrderStatus.PendingApproval,
      createdAt: new Date().toISOString(),
      decidedAt: null,
      decidedBy: null,
      rejectReason: null,
      cancelledAt: null,
      cancelledBy: null,
      customerNote: body.customerNote || null,
      printStatus: null,
      items,
      total: totalCents / 100,
    };

    sentOrders.set(key, order);

    return HttpResponse.json(order, { status: 201 });
  }),
];
