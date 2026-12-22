import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { NewProduct, PagedResult, Product } from './models';

@Injectable({ providedIn: 'root' })
export class ProductService {
  private readonly http = inject(HttpClient);
  private readonly url = '/api/products';

  // The new HTTP QUERY verb: a safe, repeatable search that has a request body.
  search(term: string, page: number) {
    return this.http.request<PagedResult<Product>>('QUERY', `${this.url}/search`, {
      body: { term, page, pageSize: 5, categories: [], sortBy: 'name', descending: false },
    });
  }

  create(product: NewProduct) { return this.http.post<Product>(this.url, product); }
  updatePrice(id: string, price: number) { return this.http.patch<Product>(`${this.url}/${id}`, { price }); }
  replace(p: Product) {
    return this.http.put<Product>(`${this.url}/${p.id}`,
      { name: p.name, category: p.category, price: p.price, stock: p.stock });
  }
  remove(id: string) { return this.http.delete<void>(`${this.url}/${id}`); }
}
