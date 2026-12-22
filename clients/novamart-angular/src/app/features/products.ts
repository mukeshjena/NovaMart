import { HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Observable, catchError, combineLatest, debounceTime, distinctUntilChanged, of, startWith, switchMap, tap } from 'rxjs';
import { AuthService } from '../core/auth.service';
import { NewProduct, PagedResult, Product } from '../core/models';
import { OrderService } from '../core/order.service';
import { ProductService } from '../core/product.service';
import { StockService } from '../core/stock.service';
import { IfAdminDirective } from '../shared/if-admin.directive';
import { InrPipe } from '../shared/inr.pipe';
import { ProductForm } from './product-form';

@Component({
  selector: 'app-products',
  imports: [ReactiveFormsModule, InrPipe, IfAdminDirective, ProductForm],
  template: `
    <h2>Products</h2>
    <input [formControl]="term" placeholder="Search by name">
    @if (message()) { <p class="error">{{ message() }}</p> }

    <table>
      <tr><th>Name</th><th>Category</th><th>Price</th><th>Stock</th><th></th></tr>
      @for (p of result()?.items ?? []; track p.id) {
        <tr>
          <td>{{ p.name }}</td><td>{{ p.category }}</td><td>{{ p.price | inr }}</td>
          <td>{{ p.type === 'Digital' ? '-' : (stock.live()[p.id] ?? p.stock) }}</td>
          <td>
            @if (auth.isLoggedIn()) { <button (click)="orders.add(p)">Add to cart</button> }
            <ng-container *appIfAdmin>
              <button (click)="raisePrice(p)">+10%</button>
              <button (click)="remove(p)">Delete</button>
            </ng-container>
          </td>
        </tr>
      } @empty {
        <tr><td colspan="5">No products found.</td></tr>
      }
    </table>

    <button [disabled]="page() <= 1" (click)="page.set(page() - 1)">Previous</button>
    Page {{ page() }} of {{ result()?.totalPages ?? 1 }}
    <button [disabled]="page() >= (result()?.totalPages ?? 1)" (click)="page.set(page() + 1)">Next</button>

    <app-product-form *appIfAdmin (created)="create($event)" />
  `,
})
export class Products {
  private readonly api = inject(ProductService);
  readonly auth = inject(AuthService);
  readonly orders = inject(OrderService);
  readonly stock = inject(StockService);

  readonly term = new FormControl('', { nonNullable: true });
  readonly page = signal(1);
  readonly message = signal('');
  private readonly version = signal(0); // bump it to reload

  // RXJS: debounce waits for the user to stop typing; switchMap cancels the older request.
  readonly result = toSignal(
    combineLatest([
      this.term.valueChanges.pipe(startWith(''), debounceTime(300), distinctUntilChanged(), tap(() => this.page.set(1))),
      toObservable(this.page),
      toObservable(this.version),
    ]).pipe(
      switchMap(([term, page]) => this.api.search(term, page).pipe(
        catchError(() => { this.message.set('Could not load products.'); return of(null as PagedResult<Product> | null); }),
      )),
    ),
  );

  create(product: NewProduct) { this.run(this.api.create(product)); }
  raisePrice(p: Product) { this.run(this.api.updatePrice(p.id, Math.round(p.price * 1.1))); }
  remove(p: Product) { if (confirm(`Delete ${p.name}?`)) this.run(this.api.remove(p.id)); }

  private run(request: Observable<unknown>) {
    this.message.set('');
    request.subscribe({
      next: () => this.version.update(v => v + 1),
      error: (e: HttpErrorResponse) => this.message.set(e.error?.detail ?? e.error?.title ?? 'Request failed'),
    });
  }
}
