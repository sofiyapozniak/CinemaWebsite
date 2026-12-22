import { getClientErrorMessage } from '../utils/apiErrors'
import { getApiFieldErrors } from '../utils/apiErrors'
import { getApiErrorMessage } from '../api'
import { useCallback, useEffect, useRef, useState } from 'react'

const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

const emptyForm = {
    movieId: '',
    date: '',
    time: '',
    basePrice: '15.00',
}

function getDateTimeParts(value) {
    const date = new Date(value)
    const pad = (number) => String(number).padStart(2, '0')

    return {
        date: `${date.getFullYear()}-${pad(date.getMonth() + 1)}-${pad(date.getDate())}`,
        time: `${pad(date.getHours())}:${pad(date.getMinutes())}`,
    }
}

function formatDateTime(value) {
    return new Date(value).toLocaleString('ru-RU', {
        day: '2-digit',
        month: 'long',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit',
    })
}

function AdminSessions({ movies }) {
    const changing = useRef(false)
    const [sessions, setSessions] = useState([])
    const [loading, setLoading] = useState(true)
    const [saving, setSaving] = useState(false)
    const [error, setError] = useState('')
    const [fieldErrors, setFieldErrors] = useState({})
    const [message, setMessage] = useState('')
    const [editingId, setEditingId] = useState(null)
    const [formOpen, setFormOpen] = useState(false)
    const [form, setForm] = useState(emptyForm)

    const token = localStorage.getItem('accessToken')

    const loadSessions = useCallback(async (showLoading = true) => {
        if (showLoading) {
            setLoading(true)
            setError('')
        }

        try {
            const response = await fetch(`${API_BASE_URL}/api/Sessions/admin`, {
                headers: {
                    Authorization: `Bearer ${token}`,
                },
            })

            const data = await response.json().catch(() => null)

            if (!response.ok) {
                throw new Error(
                    getApiErrorMessage(data, response.status) ||
                    'Не удалось загрузить сеансы.',
                )
            }

            setSessions(Array.isArray(data) ? data : [])
        } catch (err) {
            setError(getClientErrorMessage(err, 'Ошибка загрузки сеансов.'))
        } finally {
            setLoading(false)
        }
    }, [token])

    useEffect(() => {
        let active = true

        Promise.resolve().then(() => {
            if (active) {
                loadSessions(false)
            }
        })

        return () => {
            active = false
        }
    }, [loadSessions])

    function openCreateForm() {
        setEditingId(null)
        setForm({
            ...emptyForm,
            movieId: movies[0]?.id?.toString() || '',
        })
        setFormOpen(true)
        setError('')
        setMessage('')
    }

    function openEditForm(session) {
        const parts = getDateTimeParts(session.startTime)

        setEditingId(session.id)
        setForm({
            movieId: String(session.movieId),
            date: parts.date,
            time: parts.time,
            basePrice: String(session.basePrice),
        })
        setFormOpen(true)
        setError('')
        setMessage('')
    }

    function closeForm() {
        setFormOpen(false)
        setEditingId(null)
        setForm(emptyForm)
    }

    function updateField(event) {
        setError('')
        setMessage('')
        setFieldErrors({})
        const { name, value } = event.target
        setForm((current) => ({ ...current, [name]: value }))
    }

    async function saveSession(event) {
        event.preventDefault()
        setError('')
        setMessage('')

        const price = Number(form.basePrice)

        if (!form.movieId || !form.date || !form.time) {
            setFieldErrors({ movieid: !form.movieId ? 'Выберите фильм.' : '', starttime: !form.date || !form.time ? 'Укажите дату и время.' : '' })
            setError('Заполните все обязательные поля.')
            return
        }

        if (!Number.isFinite(price) || price < 0 || price > 99999999.99) {
            setFieldErrors({ baseprice: 'Укажите корректную стоимость сеанса.' })
            setError('Проверьте стоимость сеанса.')
            return
        }

        const payload = {
            movieId: Number(form.movieId),
            hallId: 1,
            startTime: `${form.date}T${form.time}:00`,
            basePrice: price,
        }

        if (changing.current) return
        changing.current = true
        setSaving(true)

        try {
            const response = await fetch(
                editingId
                    ? `${API_BASE_URL}/api/Sessions/${editingId}`
                    : `${API_BASE_URL}/api/Sessions`,
                {
                    method: editingId ? 'PUT' : 'POST',
                    headers: {
                        'Content-Type': 'application/json',
                        Authorization: `Bearer ${token}`,
                    },
                    body: JSON.stringify(payload),
                },
            )

            const data = await response.json().catch(() => null)

            if (!response.ok) {
                setFieldErrors(getApiFieldErrors(data))
                throw new Error(
                    getApiErrorMessage(data, response.status) ||
                    'Не удалось сохранить сеанс.',
                )
            }

            setMessage(
                editingId
                    ? 'Изменения сеанса сохранены.'
                    : 'Сеанс успешно добавлен.',
            )
            closeForm()
            await loadSessions()
        } catch (err) {
            setError(getClientErrorMessage(err, 'Ошибка сохранения сеанса.'))
        } finally {
            changing.current = false
            setSaving(false)
        }
    }

    async function cancelSession(session) {
        const confirmed = window.confirm(
            `Отменить сеанс фильма «${session.movieTitle}»?`,
        )

        if (!confirmed) return

        if (changing.current) return
        changing.current = true
        setSaving(true)
        setError('')
        setMessage('')

        try {
            const response = await fetch(
                `${API_BASE_URL}/api/Sessions/${session.id}/cancel`,
                {
                    method: 'PUT',
                    headers: {
                        Authorization: `Bearer ${token}`,
                    },
                },
            )

            if (!response.ok) {
                const data = await response.json().catch(() => null)
                throw new Error(
                    getApiErrorMessage(data, response.status) ||
                    'Не удалось отменить сеанс.',
                )
            }

            setMessage('Сеанс отменён.')
            await loadSessions()
        } catch (err) {
            setError(getClientErrorMessage(err, 'Ошибка отмены сеанса.'))
        } finally { changing.current = false; setSaving(false) }
    }

    return (
        <section className="admin-sessions-section">
            <div className="admin-list-heading">
                <div>
                    <h2>Расписание сеансов</h2>
                    <p className="admin-sessions-description">
                        Добавляйте сеансы, изменяйте время и отменяйте показы.
                    </p>
                </div>

                <button
                    className="admin-primary-button"
                    type="button"
                    onClick={openCreateForm}
                    disabled={movies.length === 0}
                >
                    + Добавить сеанс
                </button>
            </div>

            {message && (
                <p className="admin-success" role="status">{message}</p>
            )}

            {error && (
                <p className="admin-error" role="alert">{error}</p>
            )}

            {formOpen && (
                <form className="movie-admin-form admin-session-form" onSubmit={saveSession} noValidate>
                    <div className="admin-form-heading admin-wide-field">
                        <h2>{editingId ? 'Редактирование сеанса' : 'Новый сеанс'}</h2>
                    </div>

                    <label>
                        Фильм *
                        <select
                            name="movieId"
                            value={form.movieId}
                            onChange={updateField}
                            required
                        >
                            <option value="">Выберите фильм</option>
                            {movies.map((movie) => (
                                <option key={movie.id} value={movie.id}>
                                    {movie.title}
                                </option>
                            ))}
                        </select>
                    {fieldErrors.movieid && <span className="profile-error" role="alert">{fieldErrors.movieid}</span>}
</label>

                    <label>
                        Дата *
                        <input
                            name="date"
                            type="date"
                            value={form.date}
                            onChange={updateField}
                            required
                        />
                    {fieldErrors.starttime && <span className="profile-error" role="alert">{fieldErrors.starttime}</span>}
</label>

                    <label>
                        Время начала *
                        <input
                            name="time"
                            type="time"
                            value={form.time}
                            onChange={updateField}
                            required
                        />
                    {fieldErrors.starttime && <span className="profile-error" role="alert">{fieldErrors.starttime}</span>}
</label>

                    <label>
                        Стоимость (BYN) *
                        <input
                            name="basePrice"
                            type="number"
                            min="0"
                            max="99999999.99"
                            step="0.01"
                            value={form.basePrice}
                            onChange={updateField}
                            required
                        />
                    {fieldErrors.baseprice && <span className="profile-error" role="alert">{fieldErrors.baseprice}</span>}
</label>

                    <label>
                        Зал
                        <input value="Зал 1" disabled />
                    </label>

                    <div className="admin-form-actions admin-wide-field">
                        <button
                            className="admin-primary-button"
                            type="submit"
                            disabled={saving}
                        >
                            {saving ? 'Сохранение...' : 'Сохранить'}
                        </button>

                        <button
                            className="admin-secondary-button"
                            type="button"
                            onClick={closeForm}
                            disabled={saving}
                        >
                            Отмена
                        </button>
                    </div>
                </form>
            )}

            {loading ? (
                <p className="empty-message">Загружаем сеансы...</p>
            ) : sessions.length === 0 ? (
                <p className="empty-message">Сеансов пока нет.</p>
            ) : (
                <div className="admin-session-list">
                    {sessions.map((session) => {
                        const cancelled =
                            session.status?.toLowerCase() === 'cancelled'

                        return (
                            <article className="admin-session-item" key={session.id}>
                                <div className="admin-session-info">
                                    <h3>{session.movieTitle}</h3>
                                    <p>{formatDateTime(session.startTime)}</p>
                                    <p>
                                        {session.hallName || 'Зал 1'}
                                        {' · '}
                                        {Number(session.basePrice).toFixed(2)} BYN
                                    </p>
                                    <span className={
                                        cancelled
                                            ? 'admin-session-status cancelled'
                                            : 'admin-session-status active'
                                    }>
                                        {cancelled ? 'Отменён' : 'Активен'}
                                    </span>
                                </div>

                                {!cancelled && (
                                    <div className="admin-session-actions">
                                        <button
                                            className="admin-edit-button"
                                            type="button"
                                            onClick={() => openEditForm(session)}
                                            disabled={saving}
                                        >
                                            Изменить
                                        </button>

                                        <button
                                            className="admin-danger-button"
                                            type="button"
                                            onClick={() => cancelSession(session)}
                                            disabled={saving}
                                        >
                                            Отменить
                                        </button>
                                    </div>
                                )}
                            </article>
                        )
                    })}
                </div>
            )}
        </section>
    )
}

export default AdminSessions
