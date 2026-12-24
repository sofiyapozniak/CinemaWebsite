import { useEffect, useRef, useState } from 'react'
import { request } from '../api'

function Chart({ title, points, unit }) {
    const values = points.map(point => point.value)
    const min = Math.min(0, ...values), max = Math.max(1, ...values)
    const coords = points.map((point, index) => `${30 + index * 540 / Math.max(1, points.length - 1)},${165 - (point.value - min) * 140 / (max - min)}`).join(' ')
    return <article className="statistics-card">
        <h3>{title}</h3>
        {values.every(value => value === 0) ? <p className="empty-message">За этот период данных нет.</p> : <>
            <svg viewBox="0 0 600 200" role="img" aria-label={`${title}, ${unit}. Точные значения в таблице ниже.`}>
                <text x="5" y="16">{max.toFixed(1)} {unit}</text>
                <line x1="30" y1="165" x2="570" y2="165" stroke="currentColor" opacity=".3" />
                <polyline points={coords} fill="none" stroke="var(--cinema-pink)" strokeWidth="3" />
                {points.length === 1 && <circle cx="30" cy={165 - (points[0].value - min) * 140 / (max - min)} r="5" fill="var(--cinema-pink)" />}
                <text x="30" y="193">{points[0]?.label}</text><text x="570" y="193" textAnchor="end">{points.at(-1)?.label}</text>
            </svg>
            <details><summary>Посмотреть значения</summary><div className="statistics-table"><table><thead><tr><th>Дата / фильм</th><th>{unit}</th></tr></thead><tbody>
                {points.map((point, i) => <tr key={i}><td>{point.label}</td><td>{point.value.toLocaleString('ru-RU', { maximumFractionDigits: 2 })}</td></tr>)}
            </tbody></table></div></details>
        </>}
    </article>
}

function initialPeriod() {
    const now = new Date()
    const end = now.toISOString().slice(0, 10)
    now.setDate(now.getDate() - 29)
    return { from: now.toISOString().slice(0, 10), to: end, group: 'day' }
}

export default function AdminStatistics() {
    const [period, setPeriod] = useState(initialPeriod)
    const [data, setData] = useState(null)
    const [error, setError] = useState('')
    const [loading, setLoading] = useState(true)
    const sending = useRef(false)
    const version = useRef(0)
    const initial = useRef(period)
    useEffect(() => {
        let cancelled = false
        const id = ++version.current
        request('/api/admin/statistics?' + new URLSearchParams(initial.current), { auth: true })
            .then(result => { if (!cancelled && id === version.current) setData(result) })
            .catch(error => { if (!cancelled && id === version.current) setError(error.message) })
            .finally(() => { if (!cancelled && id === version.current) setLoading(false) })
        return () => { cancelled = true }
    }, [])
    async function submit(event) {
        event.preventDefault()
        if (sending.current) return
        sending.current = true; setLoading(true); setData(null); setError('')
        ++version.current
        try { setData(await request('/api/admin/statistics?' + new URLSearchParams(period), { auth: true })) }
        catch (error) { setError(error.message) }
        finally { sending.current = false; setLoading(false) }
    }
    const series = key => data.points.map(point => ({ label: point.date.slice(0, 10), value: point[key] }))
    return <section className="admin-statistics">
        <form className="statistics-filters" onSubmit={submit}>
            <label>С даты<input type="date" value={period.from} required onChange={event => setPeriod({ ...period, from: event.target.value })} /></label>
            <label>По дату<input type="date" value={period.to} required onChange={event => setPeriod({ ...period, to: event.target.value })} /></label>
            <label>Группировка<select value={period.group} onChange={event => setPeriod({ ...period, group: event.target.value })}><option value="day">По дням</option><option value="month">По месяцам</option></select></label>
            <button className="admin-primary-button" disabled={loading}>{loading ? 'Загружаем…' : 'Показать'}</button>
        </form>
        {error && <p className="admin-error" role="alert">{error}</p>}
        {!data && !error && <p role="status">Загружаем статистику…</p>}
        {data && <>
            <p className="statistics-note">Выручка учитывает оплаты и возвраты по дате операции. Билеты — оплаченные и невозвращённые, по дате создания бронирования. Отзывы и оценки — по дате публикации отзыва в выбранном периоде.</p>
            <div className="statistics-grid">
                <Chart title="Продажи за вычетом возвратов" unit="BYN" points={series('revenue')} />
                <Chart title="Количество проданных билетов" unit="билетов" points={series('tickets')} />
                <Chart title="Новые отзывы" unit="отзывов" points={series('reviews')} />
                <article className="statistics-card"><h3>Средние оценки фильмов</h3><p>До 20 фильмов с наибольшим количеством отзывов за период.</p>
                    {data.ratings.length === 0 ? <p className="empty-message">Оценок за этот период нет.</p> : data.ratings.map(film => <div className="rating-bar" key={film.movieId}>
                        <span>{film.title}</span><meter min="0" max="10" value={film.rating} aria-label={`Рейтинг ${film.title}`} /><strong>{film.rating.toFixed(1)} / 10</strong><small>{film.count} отзывов</small>
                    </div>)}
                </article>
            </div>
        </>}
    </section>
}
