import { useCallback, useState, type FormEvent } from 'react'
import { api } from '../api/client'
import type { Product } from '../api/types'
import { useAuth } from '../auth/AuthContext'
import { useCart } from '../cart/CartContext'
import { ProductRow } from '../components/ProductRow'
import { useDebounce } from '../hooks/useDebounce'
import { useProducts } from '../hooks/useProducts'
import { useStockHub } from '../hooks/useStockHub'

export function ProductsPage() {
  const [term, setTerm] = useState('')
  const [page, setPage] = useState(1)
  const [message, setMessage] = useState('')
  const { data, error, reload } = useProducts(useDebounce(term), page)
  const { user, isAdmin } = useAuth()
  const { dispatch } = useCart()
  const liveStock = useStockHub()

  const run = useCallback(async (request: Promise<unknown>) => {
    try { await request; setMessage(''); reload() }
    catch (e) { setMessage((e as Error).message) }
  }, [reload])

  // useCallback keeps the same function between renders, so memo rows are not re-rendered.
  const add = useCallback((product: Product) => dispatch({ type: 'add', product }), [dispatch])
  const raise = useCallback((p: Product) =>
    run(api(`/api/products/${p.id}`, { method: 'PATCH', body: { price: Math.round(p.price * 1.1) } })), [run])
  const remove = useCallback((p: Product) => {
    if (confirm(`Delete ${p.name}?`)) void run(api(`/api/products/${p.id}`, { method: 'DELETE' }))
  }, [run])

  function create(event: FormEvent<HTMLFormElement>) {
    event.preventDefault() // stop the full page reload
    const form = event.currentTarget
    const f = Object.fromEntries(new FormData(form)) as Record<string, string> // UNCONTROLLED form
    void run(api('/api/products', {
      method: 'POST',
      body: { ...f, price: Number(f.price), stock: Number(f.stock), weightKg: f.type === 'Physical' ? 1 : null },
    }).then(() => form.reset()))
  }

  return (
    <>
      <h2>Products</h2>
      <input value={term} placeholder="Search by name" /* CONTROLLED input */
        onChange={(e) => { setTerm(e.target.value); setPage(1) }} />
      {(error || message) && <p className="error">{error || message}</p>}

      <table>
        <tbody>
          {data?.items.map((p) => (
            // KEY: lets React match rows between renders. Use a stable id, never the index.
            <ProductRow key={p.id} product={p} stock={liveStock[p.id] ?? p.stock} canBuy={user !== null}
              isAdmin={isAdmin} onAdd={add} onRaise={raise} onDelete={remove} />
          ))}
        </tbody>
      </table>

      <button disabled={page <= 1} onClick={() => setPage(page - 1)}>Previous</button>
      Page {page} of {data?.totalPages ?? 1}
      <button disabled={page >= (data?.totalPages ?? 1)} onClick={() => setPage(page + 1)}>Next</button>

      {isAdmin && (
        <form className="card" onSubmit={create}>
          <input name="name" placeholder="Name" required />
          <input name="sku" placeholder="SKU" required />
          <input name="category" placeholder="Category" defaultValue="Accessories" required />
          <input name="price" type="number" min="1" placeholder="Price" required />
          <input name="stock" type="number" min="0" placeholder="Stock" required />
          <select name="type"><option>Physical</option><option>Digital</option></select>
          <button>Add product</button>
        </form>
      )}
    </>
  )
}
