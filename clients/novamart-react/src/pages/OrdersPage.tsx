import { useEffect, useRef, useState } from 'react'
import { api } from '../api/client'
import type { Order } from '../api/types'
import { useCart } from '../cart/CartContext'
import { inr } from '../components/ProductRow'

export function OrdersPage() {
  const { lines, total, dispatch } = useCart()
  const [orders, setOrders] = useState<Order[]>([])
  const [message, setMessage] = useState('')
  const [busy, setBusy] = useState(false)
  const key = useRef(crypto.randomUUID()) // useRef: survives renders without causing one

  const load = () => api<Order[]>('/api/orders').then(setOrders).catch((e: Error) => setMessage(e.message))
  useEffect(() => { void load() }, [])

  async function place() {
    setBusy(true)
    try {
      await api('/api/orders', {
        method: 'POST',
        headers: { 'Idempotency-Key': key.current },
        body: { lines: lines.map((l) => ({ productId: l.product.id, quantity: l.quantity })) },
      })
      key.current = crypto.randomUUID()
      dispatch({ type: 'clear' })
      await load()
    } catch (e) {
      setMessage((e as Error).message)
    } finally {
      setBusy(false)
    }
  }

  const cancel = async (id: string) => { await api(`/api/orders/${id}/cancel`, { method: 'POST' }); await load() }

  return (
    <>
      <h2>Cart</h2>
      {lines.map((l) => <p key={l.product.id}>{l.product.name} x {l.quantity}</p>)}
      <p>Total: {inr.format(total)}</p>
      <button disabled={!lines.length || busy} onClick={place}>Place order</button>
      {message && <p className="error">{message}</p>}

      <h2>My orders</h2>
      <table>
        <tbody>
          {orders.map((o) => (
            <tr key={o.id}>
              <td>{new Date(o.createdAtUtc).toLocaleString()}</td>
              <td>{inr.format(o.total)}</td>
              <td>{o.status}</td>
              <td>{o.status === 'Placed' && <button onClick={() => cancel(o.id)}>Cancel</button>}</td>
            </tr>
          ))}
        </tbody>
      </table>
    </>
  )
}
