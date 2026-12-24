import { getClientErrorMessage } from '../utils/apiErrors'
import { getApiFieldErrors } from '../utils/apiErrors'

import { useCallback, useEffect, useRef, useState } from 'react'
import TicketDetailsModal from './TicketDetailsModal'
import { api, getApiErrorMessage } from '../api'
import {
    formatDate,
    formatDateTime,
    formatMoney,
    formatTime,
    ticketStatusLabels,
    transactionTypeLabels,
} from '../utils/format'
import './Booking.css'
import './Profile.css'

const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

const PROFILE_API_URL = `${API_BASE_URL}/api/Profile`
const BALANCE_API_URL = `${API_BASE_URL}/api/Balance/top-up`

function getPosterUrl(url) {
    if (!url) return ''

    return url.startsWith('http://') || url.startsWith('https://')
        ? url
        : `${API_BASE_URL}${url.startsWith('/') ? '' : '/'}${url}`
}

// Сервер возвращает ошибки валидации либо массивом объектов { field, message },
// либо словарём «поле: список сообщений».
async function getErrorMessage(response, setFields) {
    const data = await response.json().catch(() => null)
    setFields?.(getApiFieldErrors(data))
    return getApiErrorMessage(data, response.status)
}

function Profile({ onBack, startTopUp = false, onTopUpSuccess, onResumePurchase }) {
    const savingProfile = useRef(false)
    const toppingUp = useRef(false)
    const refundInFlight = useRef(false)
    const avatarInFlight = useRef(false)
    const [profile, setProfile] = useState(null)
    const [avatarFile, setAvatarFile] = useState(null)
    const [avatarPreview, setAvatarPreview] = useState('')
    const [avatarLoading, setAvatarLoading] = useState(false)
    const [avatarError, setAvatarError] = useState('')
    const [avatarMessage, setAvatarMessage] = useState('')
    const [form, setForm] = useState({
        firstName: '',
        lastName: '',
        phone: '',
    })

    const [loading, setLoading] = useState(true)
    const [saving, setSaving] = useState(false)
    const [error, setError] = useState('')
    const [fieldErrors, setFieldErrors] = useState({})
    const [message, setMessage] = useState('')

    const [topUpOpen, setTopUpOpen] = useState(startTopUp)
    const [amount, setAmount] = useState('')
    const [topUpLoading, setTopUpLoading] = useState(false)

    const [tickets, setTickets] = useState([])
    const [transactions, setTransactions] = useState([])
    const [historyLoading, setHistoryLoading] = useState(true)
    const [historyError, setHistoryError] = useState('')
    const [detailsTicketId, setDetailsTicketId] = useState(null)
    const detailsTicket = tickets.find(ticket => ticket.id === detailsTicketId)
    const historyVersion = useRef(0)
    const [openingTicket, setOpeningTicket] = useState(false)
    const ticketRequest = useRef(false)
    const [refunding, setRefunding] = useState(false)

    const token = localStorage.getItem('accessToken')

    useEffect(() => {
        if (!avatarFile) return undefined

        const previewUrl = URL.createObjectURL(avatarFile)
        let active = true
        queueMicrotask(() => {
            if (active) setAvatarPreview(previewUrl)
        })

        return () => {
            active = false
            URL.revokeObjectURL(previewUrl)
        }
    }, [avatarFile])

    const loadProfile = useCallback(async () => {
        if (!token) {
            setError('Необходимо войти в аккаунт.')
            setLoading(false)
            return
        }

        try {
            const response = await fetch(PROFILE_API_URL, {
                headers: {
                    Authorization: `Bearer ${token}`,
                },
            })

            if (!response.ok) {
                throw new Error(await getErrorMessage(response, setFieldErrors))
            }

            const data = await response.json()

            setProfile(data)
            setForm({
                firstName: data.firstName ?? '',
                lastName: data.lastName ?? '',
                phone: data.phone ?? '',
            })
        } catch (err) {
            setError(getClientErrorMessage(err, 'Не удалось загрузить профиль.'))
        } finally {
            setLoading(false)
        }
    }, [token])

    useEffect(() => {
        let active = true

        Promise.resolve().then(() => {
            if (active) {
                loadProfile()
            }
        })

        return () => {
            active = false
        }
    }, [loadProfile])

    const loadHistory = useCallback(async () => {
        const version = ++historyVersion.current
        setHistoryLoading(true)
        setHistoryError('')

        try {
            const [ticketList, transactionList] = await Promise.all([
                api.getMyTickets(),
                api.getTransactions(),
            ])

            if (version !== historyVersion.current) return
            setTickets(Array.isArray(ticketList) ? ticketList : [])
            setTransactions(
                Array.isArray(transactionList) ? transactionList : [],
            )
        } catch (err) {
            if (version !== historyVersion.current) return
            setHistoryError(
                err.message ||
                    'Не удалось загрузить билеты и историю операций.',
            )
        } finally {
            if (version === historyVersion.current) setHistoryLoading(false)
        }
    }, [])

    useEffect(() => {
        Promise.resolve().then(() => {
            loadHistory()
        })
    }, [loadHistory])

    function updateField(event) {
        setFieldErrors({})
        const { name, value } = event.target

        setForm((current) => ({
            ...current,
            [name]: value,
        }))
    }

    function handleAvatarSelection(event) {
        const file = event.target.files?.[0] ?? null
        setAvatarPreview('')
        setAvatarError('')
        setAvatarMessage('')

        if (!file) {
            setAvatarFile(null)
            return
        }

        if (file.type && !['image/jpeg', 'image/png', 'image/webp'].includes(file.type)) {
            setAvatarFile(null)
            setAvatarError('Подходят только фотографии JPEG, PNG и WebP.')
            event.target.value = ''
            return
        }

        if (file.size > 2 * 1024 * 1024) {
            setAvatarFile(null)
            setAvatarError('Максимальный размер фотографии — 2 МБ.')
            event.target.value = ''
            return
        }

        setAvatarFile(file)
    }

    async function handleAvatarUpload() {
        if (!avatarFile || avatarInFlight.current) return
        avatarInFlight.current = true

        setAvatarError('')
        setAvatarMessage('')
        setAvatarLoading(true)

        try {
            const data = await api.uploadAvatar(avatarFile)
            setProfile((current) => ({ ...current, avatarUrl: data.avatarUrl }))
            setAvatarFile(null)
            setAvatarPreview('')
            setAvatarMessage(data.message || 'Фотография профиля обновлена.')
        } catch (err) {
            setAvatarError(getClientErrorMessage(err, 'Не удалось загрузить фотографию.'))
        } finally {
            avatarInFlight.current = false
            setAvatarLoading(false)
        }
    }

    async function handleAvatarDelete() {
        if (avatarInFlight.current) return
        avatarInFlight.current = true

        setAvatarError('')
        setAvatarMessage('')
        setAvatarLoading(true)

        try {
            const data = await api.deleteAvatar()
            setProfile((current) => ({ ...current, avatarUrl: null }))
            setAvatarFile(null)
            setAvatarPreview('')
            setAvatarMessage(data.message || 'Фотография профиля удалена.')
        } catch (err) {
            setAvatarError(getClientErrorMessage(err, 'Не удалось удалить фотографию.'))
        } finally {
            avatarInFlight.current = false
            setAvatarLoading(false)
        }
    }

    async function handleProfileSubmit(event) {
        event.preventDefault()
        if (savingProfile.current) return
        savingProfile.current = true
        setError('')
        setMessage('')
        setSaving(true)

        try {
            const response = await fetch(PROFILE_API_URL, {
                method: 'PUT',
                headers: {
                    'Content-Type': 'application/json',
                    Authorization: `Bearer ${token}`,
                },
                body: JSON.stringify({
                    firstName: form.firstName.trim(),
                    lastName: form.lastName.trim(),
                    phone: form.phone.trim() || null,
                }),
            })

            if (!response.ok) {
                throw new Error(await getErrorMessage(response, setFieldErrors))
            }

            const data = await response.json()

            setProfile((current) => ({
                ...current,
                ...data,
            }))

            setMessage('Данные профиля успешно сохранены.')
        } catch (err) {
            setError(getClientErrorMessage(err, 'Не удалось сохранить изменения.'))
        } finally {
            savingProfile.current = false
            setSaving(false)
        }
    }

    async function handleTopUp(event) {
        event.preventDefault()
        setFieldErrors({})
        if (toppingUp.current) return
        setError('')
        setMessage('')

        const value = Number(amount)

        if (!Number.isFinite(value) || value < 1 || value > 5000) {
            setFieldErrors({ amount: 'Введите сумму от 1 до 5000 BYN.' })
            setError('Проверьте сумму пополнения.')
            return
        }

        if (Number(value.toFixed(2)) !== value) {
            setFieldErrors({ amount: 'Сумма может содержать не более двух знаков после запятой.' })
            setError('Проверьте сумму пополнения.')
            return
        }

        toppingUp.current = true
        setTopUpLoading(true)

        try {
            const response = await fetch(BALANCE_API_URL, {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json',
                    Authorization: `Bearer ${token}`,
                },
                body: JSON.stringify({ amount: value }),
            })

            if (!response.ok) {
                throw new Error(await getErrorMessage(response, setFieldErrors))
            }

            const data = await response.json()

            setProfile((current) => ({
                ...current,
                balance: data.balance,
            }))

            setAmount('')
            setTopUpOpen(false)
            setMessage(data.message || 'Баланс успешно пополнен.')

            // В истории операций появляется новое пополнение.
            loadHistory()
            onTopUpSuccess?.()
        } catch (err) {
            setError(getClientErrorMessage(err, 'Не удалось пополнить баланс.'))
        } finally {
            toppingUp.current = false
            setTopUpLoading(false)
        }
    }

    // Возвращает текст ошибки или null, если возврат прошёл успешно.
    async function handleRefund(ticket) {
        if (refundInFlight.current) return 'Возврат уже выполняется.'
        refundInFlight.current = true
        setRefunding(true)

        try {
            const data = await api.refundTicket(ticket.id)
            ++historyVersion.current

            setError('')
            setMessage(
                data?.ticket?.status === 'refunded' ? (data.message || 'Билет возвращён, деньги зачислены на баланс.') : '',
            )

            // Обновляем единый источник карточки и модального окна до запроса истории.
            if (data?.ticket?.status !== 'refunded') {
                await loadHistory()
                throw new Error('Сервер не подтвердил статус возврата. Обновите список билетов перед повторной попыткой.')
            }
            setTickets(current => current.map(item => item.id === ticket.id ? data.ticket : item))
            await Promise.all([loadProfile(), loadHistory()])

            return null
        } catch (err) {
            return getClientErrorMessage(err, 'Не удалось вернуть билет.')
        } finally {
            refundInFlight.current = false
            setRefunding(false)
        }
    }

    async function openTicket(ticket) {
        if (ticketRequest.current) return
        ticketRequest.current = true
        setOpeningTicket(true)
        setHistoryError('')
        try {
            const fresh = await api.getTicket(ticket.id)
            ++historyVersion.current
            setHistoryLoading(false)
            setTickets(current => current.map(item => item.id === fresh.id ? fresh : item))
            setDetailsTicketId(fresh.id)
        } catch (error) { setHistoryError(getClientErrorMessage(error, 'Не удалось обновить билет. Повторите попытку.')) }
        finally { ticketRequest.current = false; setOpeningTicket(false) }
    }

    function renderHistoryError() {
        return (
            <div className="booking-empty">
                <p className="profile-error" role="alert">
                    {historyError}
                </p>
                <button
                    className="profile-secondary-button"
                    type="button"
                    onClick={loadHistory}
                >
                    Повторить
                </button>
            </div>
        )
    }

    if (loading) {
        return (
            <main className="profile-page">
                <p className="profile-loading">Загрузка профиля...</p>
            </main>
        )
    }

    if (!profile) {
        return (
            <main className="profile-page">
                <p className="profile-error">{error || 'Профиль не найден.'}</p>
                <button className="profile-secondary-button" onClick={onBack}>
                    Вернуться на сайт
                </button>
            </main>
        )
    }

    return (
        <main className="profile-page">
            {onResumePurchase && <PurchaseReturnNotice onResume={onResumePurchase} busy={topUpLoading} />}
            {message && <p className="profile-success" role="status">{message}</p>}
            <div className="profile-heading">
                <div>
                    <span className="profile-eyebrow">CinemaWebsite</span>
                    <h1>Личный кабинет</h1>
                    <p>Управляйте личными данными и балансом.</p>
                </div>

                <button
                    className="profile-secondary-button"
                    type="button"
                    onClick={onBack}
                >
                    ← Вернуться на сайт
                </button>
            </div>

            <div className="profile-layout">
                <section className="profile-card">
                    <h2>Личные данные</h2>

                    <div className="profile-avatar-editor">
                        {avatarPreview || profile.avatarUrl ? (
                            <img
                                className="profile-avatar"
                                src={avatarPreview || getPosterUrl(profile.avatarUrl)}
                                alt="Фотография профиля"
                            />
                        ) : (
                            <div className="profile-avatar profile-avatar-fallback" aria-hidden="true">
                                {(profile.firstName?.[0] ?? '') + (profile.lastName?.[0] ?? '')}
                            </div>
                        )}

                        <div className="profile-avatar-controls">
                            <label className="profile-secondary-button profile-avatar-select">
                                {profile.avatarUrl ? 'Выбрать новую фотографию' : 'Выбрать фотографию'}
                                <input
                                    type="file"
                                    accept="image/jpeg,image/png,image/webp"
                                    onChange={handleAvatarSelection}
                                    disabled={avatarLoading}
                                />
                            </label>

                            {avatarFile && (
                                <>
                                    <span className="profile-hint">{avatarFile.name}</span>
                                    <button
                                        className="profile-primary-button"
                                        type="button"
                                        onClick={handleAvatarUpload}
                                        disabled={avatarLoading}
                                    >
                                        {avatarLoading ? 'Загрузка...' : 'Загрузить фотографию'}
                                    </button>
                                    <button
                                        className="profile-secondary-button"
                                        type="button"
                                        onClick={() => setAvatarFile(null)}
                                        disabled={avatarLoading}
                                    >
                                        Отменить выбор
                                    </button>
                                </>
                            )}

                            {profile.avatarUrl && !avatarFile && (
                                <button
                                    className="profile-secondary-button"
                                    type="button"
                                    onClick={handleAvatarDelete}
                                    disabled={avatarLoading}
                                >
                                    {avatarLoading ? 'Удаление...' : 'Удалить фотографию'}
                                </button>
                            )}
                        </div>
                    </div>

                    {avatarError && <p className="profile-error" role="alert">{avatarError}</p>}
                    {avatarMessage && <p className="profile-success" role="status">{avatarMessage}</p>}

                    <form className="profile-form" onSubmit={handleProfileSubmit}>
                        <label>
                            Имя
                            <input
                                name="firstName"
                                value={form.firstName}
                                onChange={updateField}
                                maxLength={100}
                                required
                            />
                        {fieldErrors.firstname && <span className="profile-error" role="alert">{fieldErrors.firstname}</span>}
</label>

                        <label>
                            Фамилия
                            <input
                                name="lastName"
                                value={form.lastName}
                                onChange={updateField}
                                maxLength={100}
                                required
                            />
                        {fieldErrors.lastname && <span className="profile-error" role="alert">{fieldErrors.lastname}</span>}
</label>

                        <label>
                            Электронная почта
                            <input
                                value={profile.email ?? ''}
                                disabled
                                readOnly
                            />
                            <span className="profile-hint">
                                Email нельзя изменить.
                            </span>
                        </label>

                        <label>
                            Телефон
                            <input
                                name="phone"
                                type="tel"
                                value={form.phone}
                                onChange={updateField}
                                placeholder="+375291234567"
                                maxLength={13}
                            />
                            <span className="profile-hint">
                                Формат: +375 и номер мобильного телефона.
                            </span>
                        {fieldErrors.phone && <span className="profile-error" role="alert">{fieldErrors.phone}</span>}
</label>

                        <button
                            className="profile-primary-button"
                            type="submit"
                            disabled={saving}
                        >
                            {saving ? 'Сохранение...' : 'Сохранить изменения'}
                        </button>
                    </form>
                </section>

                <section className="profile-card profile-balance-card">
                    <h2>Мой баланс</h2>

                    <div className="profile-balance">
                        {Number(profile.balance ?? 0).toFixed(2)}
                        <span>BYN</span>
                    </div>

                    <p>
                        Средства используются для покупки билетов на сеансы.
                    </p>

                    <button
                        className="profile-primary-button"
                        type="button"
                        onClick={() => {
                            setError('')
                            setMessage('')
                            setTopUpOpen(true)
                        }}
                    >
                        Пополнить баланс
                    </button>
                </section>
            </div>

            <section className="profile-card booking-history-card">
                <h2>Мои билеты</h2>
                <p className="booking-section-note">
                    Вернуть билет можно не позднее чем за 1 час до начала
                    сеанса. Деньги возвращаются на баланс.
                </p>

                {historyLoading ? (
                    <p className="profile-loading">Загружаем билеты...</p>
                ) : historyError ? (
                    renderHistoryError()
                ) : tickets.length === 0 ? (
                    <p className="booking-empty">
                        У вас пока нет билетов. Выберите фильм в афише,
                        чтобы купить билет.
                    </p>
                ) : (
                    <div className="ticket-list">
                        {tickets.map((ticket) => (
                            <article
                                className={`ticket-item${
                                    ticket.status === 'refunded' ? ' refunded' : ''
                                }`}
                                key={ticket.id}
                            >
                                {ticket.posterUrl ? (
                                    <img
                                        className="ticket-poster"
                                        src={getPosterUrl(ticket.posterUrl)}
                                        alt={ticket.movieTitle}
                                    />
                                ) : (
                                    <div className="ticket-poster ticket-poster-empty" />
                                )}

                                <div className="ticket-info">
                                    <h3>{ticket.movieTitle}</h3>
                                    <p>
                                        {formatDate(ticket.startTime)},{' '}
                                        {formatTime(ticket.startTime)}
                                    </p>
                                    <p>
                                        {ticket.hallName}, ряд {ticket.rowNumber},
                                        {' '}место {ticket.seatNumber}
                                        {' · '}
                                        {ticket.seatTypeName}
                                    </p>
                                </div>

                                <div className="ticket-side">
                                    <span
                                        className={`ticket-status ${ticket.status}`}
                                    >
                                        {ticketStatusLabels[ticket.status] ??
                                            ticket.status}
                                    </span>
                                    <span className="ticket-price">
                                        {formatMoney(ticket.price)}
                                    </span>
                                </div>

                                <div className="ticket-actions">
                                    <button
                                        className="profile-secondary-button"
                                        type="button"
                                        disabled={openingTicket}
                                        onClick={() => openTicket(ticket)}
                                    >
                                        Подробнее
                                    </button>

                                    {ticket.canRefund && (
                                        <button
                                            className="profile-primary-button"
                                            type="button"
                                            disabled={openingTicket}
                                        onClick={() => openTicket(ticket)}
                                        >
                                            Вернуть
                                        </button>
                                    )}
                                </div>
                            </article>
                        ))}
                    </div>
                )}
            </section>

            <section className="profile-card booking-history-card">
                <h2>История операций</h2>

                {historyLoading ? (
                    <p className="profile-loading">
                        Загружаем историю операций...
                    </p>
                ) : historyError ? (
                    renderHistoryError()
                ) : transactions.length === 0 ? (
                    <p className="booking-empty">
                        Операций пока не было. Пополните баланс, чтобы купить
                        билеты.
                    </p>
                ) : (
                    <div className="history-table-wrap">
                        <table className="history-table">
                            <thead>
                                <tr>
                                    <th>Дата</th>
                                    <th>Операция</th>
                                    <th>Описание</th>
                                    <th>Сумма</th>
                                </tr>
                            </thead>
                            <tbody>
                                {transactions.map((transaction) => (
                                    <tr key={transaction.id}>
                                        <td>
                                            {formatDateTime(transaction.createdAt)}
                                        </td>
                                        <td>
                                            {transactionTypeLabels[
                                                transaction.type
                                            ] ?? transaction.type}
                                        </td>
                                        <td>{transaction.description}</td>
                                        <td
                                            className={`history-amount ${
                                                transaction.isIncome
                                                    ? 'income'
                                                    : 'expense'
                                            }`}
                                        >
                                            {transaction.isIncome ? '+' : '−'}
                                            {formatMoney(transaction.amount)}
                                        </td>
                                    </tr>
                                ))}
                            </tbody>
                        </table>
                    </div>
                )}
            </section>

            {detailsTicket && (
                <TicketDetailsModal
                    ticket={detailsTicket}
                    getMediaUrl={getPosterUrl}
                    refunding={refunding}
                    onClose={() => setDetailsTicketId(null)}
                    onRefund={handleRefund}
                />
            )}



            {error && (
                <p className="profile-error" role="alert">
                    {error}
                </p>
            )}

            {topUpOpen && (
                <div className="profile-modal-overlay">
                    <section
                        className="profile-modal"
                        role="dialog"
                        aria-modal="true"
                        aria-labelledby="topup-title"
                    >
                        <button
                            className="profile-modal-close"
                            type="button"
                            onClick={() => setTopUpOpen(false)}
                            aria-label="Закрыть"
                        >
                            ×
                        </button>

                        <h2 id="topup-title">Пополнение баланса</h2>
                        <p>Введите сумму пополнения в белорусских рублях.</p>

                        <form className="profile-form" onSubmit={handleTopUp}>
                            {error && <p className="profile-error" role="alert">{error}</p>}
                            <label>
                                Сумма, BYN
                                <input
                                    type="number"
                                    min="1"
                                    max="5000"
                                    step="0.01"
                                    name="amount"
                                    value={amount}
                                    onChange={(event) => setAmount(event.target.value)}
                                    placeholder="Например, 20.00"
                                    required
                                />
                            {fieldErrors.amount && <span className="profile-error" role="alert">{fieldErrors.amount}</span>}
</label>

                            <span className="profile-hint">
                                Минимум 1 BYN, максимум 5000 BYN.
                            </span>

                            <button
                                className="profile-primary-button"
                                type="submit"
                                disabled={topUpLoading}
                            >
                                {topUpLoading ? 'Пополнение...' : 'Пополнить'}
                            </button>

                            <button
                                className="profile-secondary-button"
                                type="button"
                                onClick={() => setTopUpOpen(false)}
                                disabled={topUpLoading}
                            >
                                Отмена
                            </button>
                        </form>
                    </section>
                </div>
            )}
        </main>
    )
}

export default Profile

export function PurchaseReturnNotice({ onResume, busy = false }) {
    return <section className="profile-card" aria-label="Незавершённая покупка">
        <h2>У вас есть незавершённая покупка</h2>
        <p>Вернитесь к своему сеансу. Если 5 минут ещё не истекли, выбранные места сохранятся. Таймер не продлевается.</p>
        <button type="button" className="profile-primary-button" onClick={onResume} disabled={busy}>Продолжить покупку</button>
    </section>
}
