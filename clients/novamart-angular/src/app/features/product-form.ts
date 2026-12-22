import { Component, inject, output } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { NewProduct } from '../core/models';

// CHILD COMPONENT: it does not call the API. It only tells its parent what the user entered (output).
@Component({
  selector: 'app-product-form',
  imports: [ReactiveFormsModule],
  template: `
    <form class="card" [formGroup]="form" (ngSubmit)="save()">
      <input formControlName="name" placeholder="Name">
      <input formControlName="sku" placeholder="SKU">
      <input formControlName="category" placeholder="Category">
      <input type="number" formControlName="price" placeholder="Price">
      <input type="number" formControlName="stock" placeholder="Stock">
      <select formControlName="type"><option>Physical</option><option>Digital</option></select>
      <button [disabled]="form.invalid">Add product</button>
    </form>`,
})
export class ProductForm {
  readonly created = output<NewProduct>();

  readonly form = inject(FormBuilder).nonNullable.group({
    name: ['', Validators.required],
    sku: ['', Validators.required],
    category: ['Accessories', Validators.required],
    price: [100, [Validators.required, Validators.min(1)]],
    stock: [10, [Validators.required, Validators.min(0)]],
    type: ['Physical' as 'Physical' | 'Digital'],
  });

  save() {
    const value = this.form.getRawValue();
    this.created.emit({ ...value, weightKg: value.type === 'Physical' ? 1 : null });
    this.form.reset();
  }
}
