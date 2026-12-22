import { Injectable, signal } from '@angular/core';
import { HubConnectionBuilder } from '@microsoft/signalr';

// SIGNALR client: the server pushes stock changes, the page does not have to poll.
@Injectable({ providedIn: 'root' })
export class StockService {
  private readonly values = signal<Record<string, number>>({});
  readonly live = this.values.asReadonly();

  constructor() {
    const connection = new HubConnectionBuilder().withUrl('/hubs/stock').withAutomaticReconnect().build();
    connection.on('StockChanged', (productId: string, stock: number) =>
      this.values.update(v => ({ ...v, [productId]: stock })));
    connection.start().catch(error => console.warn('Live stock is not available', error));
  }
}
