import { useCallback, useEffect, useRef, useState } from 'react'
import { request, getApiFieldErrors } from '../api'

export default function MovieReviews({ movieId, currentUser, onRequireAuth }) {
    const [data, setData] = useState(null)
    const [page, setPage] = useState(1)
    const [rating, setRating] = useState('')
    const [text, setText] = useState('')
    const [error, setError] = useState('')
    const [fields, setFields] = useState({})
    const [saving, setSaving] = useState(false)
    const [message, setMessage] = useState('')
    const sending = useRef(false)
    const version = useRef(0)
    const base = `/api/movies/${movieId}/reviews`
    const load = useCallback(async () => {
        const id = ++version.current
        try {
            const result = await request(`${base}?page=${page}`, { auth: Boolean(currentUser) })
            if (id !== version.current) return
            setError('')
            setData(result)
            setRating(result.myReview?.rating?.toString() || '')
            setText(result.myReview?.text || '')
        } catch (error) { if (id === version.current) setError(error.message) }
    }, [base, page, currentUser])
    useEffect(() => {
        Promise.resolve().then(load)
        return () => { version.current += 1 }
    }, [load])

    async function submit(event) {
        event.preventDefault()
        if (sending.current) return
        const invalid = {}
        if (!text.trim()) invalid.text = 'Напишите отзыв.'
        if (!Number.isInteger(Number(rating)) || Number(rating) < 1 || Number(rating) > 10) invalid.rating = 'Выберите оценку от 1 до 10.'
        if (Object.keys(invalid).length) { setFields(invalid); setMessage(''); setError('Проверьте поля отзыва.'); return }
        sending.current = true
        setSaving(true); setError(''); setFields({}); setMessage('')
        try {
            await request(base + (data.myReview ? '/mine' : ''), {
                method: data.myReview ? 'PUT' : 'POST', auth: true, body: { rating: Number(rating), text },
            })
            setMessage('Ваш отзыв сохранён.')
            await load()
        } catch (error) {
            setError(error.message)
            setFields(getApiFieldErrors(error.data))
        } finally { sending.current = false; setSaving(false) }
    }

    return <section className="movie-reviews" aria-labelledby="reviews-heading">
        <div className="movie-reviews-heading">
            <div><span className="eyebrow">Мнение зрителей</span><h2 id="reviews-heading">Отзывы</h2></div>
            {data && <div className="movie-rating"><strong>{data.averageRating == null ? '—' : data.averageRating.toFixed(1)}</strong><span> / 10 · {data.total} отзывов</span></div>}
        </div>
        {error && <p className="admin-error" role="alert">{error}</p>}
        {message && <p className="admin-success" role="status">{message}</p>}
        {!currentUser ? <button className="booking-button" onClick={onRequireAuth}>Войти, чтобы оставить отзыв</button>
            : data?.canReview ? <form onSubmit={submit} className="review-form" noValidate>
                <h3>{data.myReview ? 'Редактировать свой отзыв' : 'Ваш отзыв'}</h3>
                <label>Оценка<select value={rating} onChange={event => { setRating(event.target.value); setFields(current => ({ ...current, rating: '' })); setError(''); setMessage('') }} required disabled={saving} aria-invalid={Boolean(fields.rating)}>
                    <option value="">Выберите оценку</option>{Array.from({ length: 10 }, (_, i) => <option key={i + 1} value={i + 1}>{i + 1}</option>)}
                </select>{fields.rating && <span className="field-error">{fields.rating}</span>}</label>
                <label>Впечатления о фильме<textarea value={text} onChange={event => { setText(event.target.value); setFields(current => ({ ...current, text: '' })); setError(''); setMessage('') }} required maxLength={3000} rows={5} disabled={saving} aria-invalid={Boolean(fields.text)} />
                    {fields.text && <span className="field-error">{fields.text}</span>}</label>
                <button className="booking-button" disabled={saving}>{saving ? 'Сохраняем…' : 'Сохранить отзыв'}</button>
            </form> : data && <p className="booking-notice">Оставить отзыв можно после завершения сеанса по купленному и невозвращённому билету.</p>}
        {!data && !error && <p role="status">Загружаем отзывы…</p>}
        {data?.total === 0 && <p className="empty-message">Отзывов пока нет.</p>}
        {data?.items.map(review => <article className="review-card" key={review.id}>
            <header><strong>{review.author}</strong><span>{review.rating}/10</span></header>
            <p>{review.text}</p>
            <small>{new Date(review.createdAt).toLocaleDateString('ru-RU')}{review.updatedAt !== review.createdAt && ' · изменён'}</small>
        </article>)}
        {data && data.total > 10 && <nav className="admin-pagination" aria-label="Страницы отзывов">
            <button disabled={page === 1 || saving} onClick={() => setPage(page - 1)}>Назад</button><span>{page} / {Math.ceil(data.total / 10)}</span>
            <button disabled={page * 10 >= data.total || saving} onClick={() => setPage(page + 1)}>Далее</button>
        </nav>}
    </section>
}
