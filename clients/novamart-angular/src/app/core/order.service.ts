import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { tap } from 'rxjs';
import { Order, Product } from './models';

interface CartLine { product: Product; quantity: number; }

// STATE IN A SERVICE: the cart survives while the user moves between pages.
@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  private readonly lines = signal<CartLine[]>([]);

  readonly cart = this.lines.asReadonly();
  readonly total = computed(() => this.lines().reduce((sum, l) => sum + l.product.price * l.quantity, 0));

  add(product: Product) {
    // IMMUTABLE update: create a new array so the signal notices the change.
    this.lines.update(lines => lines.some(l => l.product.id === product.id)
      ? lines.map(l => (l.product.id === product.id ? { ...l, quantity: l.quantity + 1 } : l))
      : [...lines, { product, quantity: 1 }]);
  }

  place(idempotencyKey: string) {
    const body = { lines: this.lines().map(l => ({ productId: l.product.id, quantity: l.quantity })) };
    return this.http
      .post<Order>('/api/orders', body, { headers: { 'Idempotency-Key': idempotencyKey } })
      .pipe(tap(() => this.lines.set([])));
  }

  mine() { return this.http.get<Order[]>('/api/orders'); }
  cancel(id: string) { return this.http.post<void>(`/api/orders/${id}/cancel`, {}); }
}
