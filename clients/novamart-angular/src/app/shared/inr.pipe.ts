import { Pipe, PipeTransform } from '@angular/core';

// CUSTOM PIPE: formats a value in the template. Pure pipes re-run only when the input changes.
@Pipe({ name: 'inr' })
export class InrPipe implements PipeTransform {
  private readonly format = new Intl.NumberFormat('en-IN', { style: 'currency', currency: 'INR' });
  transform(value: number): string { return this.format.format(value); }
}
