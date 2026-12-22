import { HubConnectionBuilder } from '@microsoft/signalr'
import { useEffect, useState } from 'react'

export function useStockHub() {
  const [stock, setStock] = useState<Record<string, number>>({})

  useEffect(() => {
    const connection = new HubConnectionBuilder().withUrl('/hubs/stock').withAutomaticReconnect().build()
    connection.on('StockChanged', (id: string, value: number) => setStock((old) => ({ ...old, [id]: value })))
    const started = connection.start().catch((e) => console.warn('Live stock is not available', e))
    return () => { void started.then(() => connection.stop()) }
  }, [])

  return stock
}
