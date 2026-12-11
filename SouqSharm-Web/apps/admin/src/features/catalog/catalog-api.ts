import type { Transport } from '@souqsharm/api-client';
import { z } from 'zod';
import { PAGE_SIZE, localizedSchema, pagedSchema } from '../shared/admin-api';

export const productItemSchema = z.object({
  id: z.string(),
  storeId: z.string(),
  name: z.string(),
  price: z.number(),
  currency: z.string(),
  totalStock: z.number().int(),
  approvalState: z.string(),
  isArchived: z.boolean(),
  submittedAtUtc: z.string(),
  version: z.number().int(),
});
export type ProductItem = z.infer<typeof productItemSchema>;

export const productDetailsSchema = z.object({
  id: z.string(),
  storeId: z.string(),
  categoryId: z.string(),
  sourceLanguage: z.string(),
  name: localizedSchema,
  description: localizedSchema.nullable().optional(),
  features: z.array(localizedSchema),
  price: z.number(),
  currency: z.string(),
  barcode: z.string().nullable().optional(),
  sku: z.string().nullable().optional(),
  totalStock: z.number().int(),
  variants: z.array(
    z.object({
      id: z.string(),
      color: z.string().nullable().optional(),
      size: z.string().nullable().optional(),
      sku: z.string().nullable().optional(),
      stock: z.number().int(),
    }),
  ),
  extras: z.array(
    z.object({
      id: z.string(),
      name: localizedSchema,
      price: z.number(),
      isAvailable: z.boolean(),
    }),
  ),
  media: z.array(
    z.object({
      fileKey: z.string(),
      kind: z.string(),
      sortOrder: z.number().int(),
      url: z.string().nullable().optional(),
    }),
  ),
  approvalState: z.string(),
  rejectionReason: z.string().nullable().optional(),
  isArchived: z.boolean(),
  version: z.number().int(),
});
export type ProductDetails = z.infer<typeof productDetailsSchema>;

/** OfferListItem carries ids only (no product/store name): documented backend gap. */
export const offerItemSchema = z.object({
  id: z.string(),
  productId: z.string(),
  storeId: z.string(),
  kind: z.string(),
  value: z.number(),
  startsAtUtc: z.string(),
  endsAtUtc: z.string(),
  approvalState: z.string(),
  rejectionReason: z.string().nullable().optional(),
  isCancelled: z.boolean(),
  version: z.number().int(),
});
export type OfferItem = z.infer<typeof offerItemSchema>;

export type ProductCategoryNode = {
  id: string;
  slug: string;
  name: Record<string, string>;
  isActive: boolean;
  children: ProductCategoryNode[];
};

export const productCategoryNodeSchema: z.ZodType<ProductCategoryNode> = z.lazy(() =>
  z.object({
    id: z.string(),
    slug: z.string(),
    name: localizedSchema,
    isActive: z.boolean(),
    children: z.array(productCategoryNodeSchema),
  }),
);

export function fetchProducts(
  transport: Transport,
  filters: { state: string; search: string; page: number },
  signal?: AbortSignal,
) {
  return transport.get('/admin/products', {
    query: {
      state: filters.state || null,
      search: filters.search || null,
      page: filters.page,
      pageSize: PAGE_SIZE,
    },
    schema: pagedSchema(productItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchPendingProducts(transport: Transport, page: number, signal?: AbortSignal) {
  return transport.get('/admin/products/pending', {
    query: { page, pageSize: PAGE_SIZE },
    schema: pagedSchema(productItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchProduct(transport: Transport, id: string, signal?: AbortSignal) {
  return transport.get(`/admin/products/${id}`, {
    schema: productDetailsSchema,
    ...(signal ? { signal } : {}),
  });
}

export function fetchOffers(
  transport: Transport,
  filters: { state: string; page: number },
  signal?: AbortSignal,
) {
  return transport.get('/admin/offers', {
    query: { state: filters.state || null, page: filters.page, pageSize: PAGE_SIZE },
    schema: pagedSchema(offerItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchPendingOffers(transport: Transport, page: number, signal?: AbortSignal) {
  return transport.get('/admin/offers/pending', {
    query: { page, pageSize: PAGE_SIZE },
    schema: pagedSchema(offerItemSchema),
    ...(signal ? { signal } : {}),
  });
}

export function fetchProductCategories(transport: Transport, signal?: AbortSignal) {
  return transport.get('/admin/product-categories', {
    schema: z.array(productCategoryNodeSchema),
    ...(signal ? { signal } : {}),
  });
}
