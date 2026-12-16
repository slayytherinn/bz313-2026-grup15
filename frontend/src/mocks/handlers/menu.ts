import { http, HttpResponse } from 'msw';
import { TABLE_7_QR_KEY, products } from '../data';
import { listCategories } from './categories';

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

    return HttpResponse.json({
      categories: listCategories().map((category) => ({
        ...category,
        products: products
          .filter((product) => product.categoryId === category.id)
          .map((product) => ({
            id: product.id,
            name: product.name,
            price: product.price,
            description: {
              tr: product.id === 101 ? 'Limon ile servis edilir.' : '',
              en: '',
              zh: '',
            },
            imageUrl: null,
            isAvailable: !product.isSoldOut,
            isFeatured: product.isFeatured,
            isBundle: product.isBundle,
            bundleItems: product.isBundle
              ? products
                  .filter((p) => p.id === 302 || p.id === 201)
                  .map((p) => ({
                    productId: p.id,
                    name: p.name,
                    quantity: 1,
                  }))
              : [],
            allergens: [],
            ingredients: product.id === 101
              ? [{
                  id: 1001,
                  name: { tr: 'Limon', en: 'Lemon', zh: '柠檬' },
                  isRemovable: true,
                }]
              : [],
          })),
      })),
    });
  }),
];
