// TypeScript INTERFACES describe the JSON shapes. They exist only at compile time.
export interface Product {
  id: string; name: string; sku: string; category: string; price: number;
  currency: string; stock: number; type: 'Physical' | 'Digital'; // UNION type
  shippingCost: number; createdAtUtc: string;
}
export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number; } // GENERIC
export interface AuthResponse { accessToken: string; expiresIn: number; email: string; roles: string[]; }
export interface Credentials { email: string; password: string; }
export interface OrderLine { productId: string; quantity: number; }
export interface Order {
  id: string; status: string; total: number; createdAtUtc: string;
  items: { productId: string; productName: string; unitPrice: number; quantity: number }[];
}
export interface Session { sessionId: string; device: string; ipAddress: string; signedInUtc: string; current: boolean; }
// Utility types: Omit removes keys, so a new product has no id yet.
export type NewProduct = Pick<Product, 'name' | 'sku' | 'category' | 'price' | 'stock' | 'type'> & { weightKg: number | null };
