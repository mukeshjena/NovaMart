import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, OnInit, inject, signal } from '@angular/core';
import { Order } from '../core/models';
import { OrderService } from '../core/order.service';
import { InrPipe } from '../shared/inr.pipe';

@Component({
  selector: 'app-orders',
  imports: [InrPipe, DatePipe],
  template: `
    <h2>Cart</h2>
    @for (line of orders.cart(); track line.product.id) {
      <p>{{ line.product.name }} x {{ line.quantity }}</p>
    }
    <p>Total: {{ orders.total() | inr }}</p>
    <button [disabled]="!orders.cart().length || busy()" (click)="place()">Place order</button>
    @if (message()) { <p class="error">{{ message() }}</p> }

    <h2>My orders</h2>
    <table>
      @for (o of history(); track o.id) {
        <tr>
          <td>{{ o.createdAtUtc | date: 'medium' }}</td>
          <td>{{ o.total | inr }}</td>
          <td>{{ o.status }}</td>
          <td>@if (o.status === 'Placed') { <button (click)="cancel(o.id)">Cancel</button> }</td>
        </tr>
      }
    </table>`,
})
export class Orders implements OnInit { // LIFECYCLE HOOK
  readonly orders = inject(OrderService);
  readonly history = signal<Order[]>([]);
  readonly message = signal('');
  readonly busy = signal(false);
  private key = crypto.randomUUID(); // the same key is re-sent if the user retries this cart

  ngOnInit() { this.load(); }

  place() {
    this.busy.set(true);
    this.orders.place(this.key).subscribe({
      next: () => { this.key = crypto.randomUUID(); this.busy.set(false); this.load(); },
      error: (e: HttpErrorResponse) => { this.busy.set(false); this.message.set(e.error?.detail ?? e.error?.title ?? 'Order failed'); },
    });
  }

  cancel(id: string) { this.orders.cancel(id).subscribe(() => this.load()); }

  private load() { this.orders.mine().subscribe(list => this.history.set(list)); }
}
