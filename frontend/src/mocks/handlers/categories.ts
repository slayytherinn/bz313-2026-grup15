import { http, HttpResponse } from 'msw';
import { categories, staff } from '../data';
import type { LocalizedText } from '../../shared/i18n/localized';

interface CategoryInput {
  name: LocalizedText;
  sortOrder: number;
}

function checkManager(request: Request) {
  const token = request.headers.get('Authorization');
  const user = staff.find(
    s => token === `Bearer mock-token-${s.id}`
  );

  if (!user) {
    return HttpResponse.json(
      { code: 'UNAUTHORIZED' },
      { status: 401 }
    );
  }

  if (user.role !== 'Manager') {
    return HttpResponse.json(
      { code: 'FORBIDDEN_ROLE' },
      { status: 403 }
    );
  }

  return null;
}

async function readInput(request: Request) {
 const body = (await request.json().catch(() => null)) as CategoryInput | null;
  if (
    !body ||
    !body.name ||
    typeof body.name.tr !== 'string' ||
    !body.name.tr.trim() ||
    body.name.tr.length > 100 ||
    !Number.isInteger(body.sortOrder) ||
    [body.name.en, body.name.zh].some(
      value => value !== undefined &&
        (typeof value !== 'string' || value.length > 100)
    )
  ) {
    return null;
  }

  return {
    name: body.name,
    sortOrder: body.sortOrder,
  };
}

function invalidCategory() {
  return HttpResponse.json(
    { code: 'VALIDATION_FAILED' },
    { status: 400 }
  );
}

export function createCategoryHandlers() {
  let records = categories.map(category => ({
    ...category,
    name: { ...category.name } as LocalizedText,
  }));

  let nextId = Math.max(...records.map(c => c.id)) + 1;

  return [
    http.get('/api/categories', ({ request }) => {
      const denied = checkManager(request);
      if (denied) return denied;

      return HttpResponse.json(
        [...records].sort((a, b) => a.sortOrder - b.sortOrder)
      );
    }),

    http.post('/api/categories', async ({ request }) => {
      const denied = checkManager(request);
      if (denied) return denied;

      const body = await readInput(request);
      if (!body) return invalidCategory();

      const category = {
        id: nextId++,
        ...body,
      };

      records.push(category);

      return HttpResponse.json(category, { status: 201 });
    }),

    http.put('/api/categories/:id', async ({ request, params }) => {
      const denied = checkManager(request);
      if (denied) return denied;

      const id = Number(params.id);
      const body = await readInput(request);

      if (!body) return invalidCategory();

      if (!records.some(c => c.id === id)) {
        return HttpResponse.json(
          { code: 'NOT_FOUND' },
          { status: 404 }
        );
      }

      const updated = { id, ...body };

      records = records.map(category =>
        category.id === id ? updated : category
      );

      return HttpResponse.json(updated);
    }),
  ];
}

export const categoryHandlers = createCategoryHandlers();