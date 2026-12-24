import { returnedHoldMessage } from '../utils/purchaseReturn'
import { holdDeadline } from '../utils/holdTimer'
import { useCallback, useEffect, useRef, useState } from 'react'
import { api } from '../api'
import lockBodyScroll from '../utils/bodyScrollLock'
import {
    formatDate,
    formatMoney,
    formatTime,
    pluralTickets,
    toKopecks,
} from '../utils/format'
import './Booking.css'

// Места группируются по рядам для отображения схемы зала.
function buildRows(seats) {
    const rows = new Map()

    seats.forEach((seat) => {
        if (!rows.has(seat.rowNumber)) {
            rows.set(seat.rowNumber, [])
        }

        rows.get(seat.rowNumber).push(seat)
    })

    return [...rows.entries()]
        .sort((a, b) => a[0] - b[0])
        .map(([rowNumber, rowSeats]) => ({
            rowNumber,
            seats: [...rowSeats].sort((a, b) => a.seatNumber - b.seatNumber),
        }))
}

function getEmailStatusMessage(status) {
    if (status === 'queued') return 'Письмо с билетами поставлено в очередь на отправку.'
    if (status === 'not_configured') return 'Отправка почты не настроена. Билеты доступны в личном кабинете.'
    if (status === 'failed') return 'Не удалось поставить письмо в очередь. Билеты доступны в личном кабинете.'
    return 'Статус отправки письма недоступен. Билеты доступны в личном кабинете.'
}

function buildSeatTypes(seats) {
    const types = new Map()

    seats.forEach((seat) => {
        types.set(seat.seatTypeName, {
            name: seat.seatTypeName,
            price: seat.price,
        })
    })

    return [...types.values()].sort((a, b) => a.price - b.price)
}

// Известные типы мест получают собственный стиль; незнакомые типы
// отображаются как стандартные.
const SEAT_TYPE_CLASSES = {
    'стандарт': 'standard',
    'комфорт': 'comfort',
    'comfort': 'comfort',
    'standard': 'standard',
    'vip': 'vip',
}

function seatTypeClass(name) {
    return SEAT_TYPE_CLASSES[String(name).toLowerCase().trim()] ?? 'standard'
}

function BookingModal({
    session,
    currentUser,
    onClose,
    onRequireAuth,
    onShowTickets,
    onTopUp,
    onPurchased,
    onHoldChanged,
}) {
    const [layout, setLayout] = useState(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [needTopUp, setNeedTopUp] = useState(false)
    const [selectedIds, setSelectedIds] = useState([])
    const [purchasing, setPurchasing] = useState(false)
    const [result, setResult] = useState(null)

    const [holding, setHolding] = useState(false)
    const [remaining, setRemaining] = useState(0)
    const requestVersion = useRef(0)
    const changing = useRef(false)
    const deadline = useRef(0)
    const timedHoldId = useRef(null)
    const returnChecked = useRef(false)
    const resultRef = useRef(false)

    const applyLayout = useCallback((data, sentAt) => {
        setLayout(data)
        setSelectedIds(data.seats.filter(seat => seat.state === 'selected').map(seat => seat.id))
        const now = Date.now()
        deadline.current = holdDeadline(data, sentAt, now, timedHoldId.current, deadline.current)
        timedHoldId.current = data.holdBookingId
        setRemaining(Math.max(0, Math.ceil((deadline.current - now) / 1000)))
    }, [])

    const loadSeats = useCallback(async (quiet = false) => {
        if (changing.current) return
        const version = ++requestVersion.current
        if (!quiet) setLoading(true)
        const sentAt = Date.now()
        try {
            const data = await api.getSessionSeats(session.id)
            if (version === requestVersion.current) {
                if (timedHoldId.current && !data.holdBookingId && !resultRef.current) {
                    setNeedTopUp(false)
                    setError('Срок удержания закончился. Выберите свободные места заново.')
                }
                applyLayout(data, sentAt)
                if (session.returnHoldId && !returnChecked.current) {
                    returnChecked.current = true
                    setError(returnedHoldMessage({ holdId: session.returnHoldId }, data))
                }
            }
        } catch (err) {
            if (version === requestVersion.current) setError(err.message || 'Не удалось обновить схему зала.')
        } finally {
            if (version === requestVersion.current) setLoading(false)
        }
    }, [session.id, session.returnHoldId, applyLayout])

    useEffect(() => {
        let cancelled = false
        let timeout
        async function poll(first = false) {
            await loadSeats(!first)
            if (!cancelled) timeout = setTimeout(poll, 4000)
        }
        Promise.resolve().then(() => { if (!cancelled) poll(true) })
        return () => { cancelled = true; clearTimeout(timeout); requestVersion.current += 1 }
    }, [loadSeats, currentUser?.userId])

    useEffect(() => {
        const timer = setInterval(() => setRemaining(Math.max(0, Math.ceil((deadline.current - Date.now()) / 1000))), 1000)
        return () => clearInterval(timer)
    }, [])

    useEffect(() => {
        function handleKeyDown(event) {
            if (event.key === 'Escape' && !purchasing) onClose()
        }

        document.addEventListener('keydown', handleKeyDown)
        const unlockScroll = lockBodyScroll()

        return () => {
            document.removeEventListener('keydown', handleKeyDown)
            unlockScroll()
        }
    }, [onClose, purchasing])

    const seats = layout?.seats ?? []
    const isBookable = layout?.isBookable ?? false
    const canSelect = isBookable && Boolean(currentUser)

    const selectedSeats = selectedIds
        .map((id) => seats.find((seat) => seat.id === id))
        .filter(Boolean)

    const totalKopecks = selectedSeats.reduce(
        (sum, seat) => sum + toKopecks(seat.price),
        0,
    )

    async function toggleSeat(seat, sentAt) {
        if (!canSelect || seat.isTaken || changing.current) return
        changing.current = true
        const version = ++requestVersion.current
        setHolding(true)
        setError('')
        setNeedTopUp(false)
        const ids = selectedIds.includes(seat.id) ? selectedIds.filter(id => id !== seat.id) : [...selectedIds, seat.id]
        try {
            const data = await api.holdSeats(session.id, ids, layout.holdBookingId)
            if (version === requestVersion.current) {
                applyLayout(data, sentAt)
                onHoldChanged?.(ids.length ? data.holdBookingId : null)
            }
        } catch (err) {
            if (version === requestVersion.current) setError(err.message || 'Не удалось удержать места.')
        } finally {
            changing.current = false
            setHolding(false)
            await loadSeats(true)
        }
    }

    async function handlePurchase() {
        if (selectedIds.length === 0 || changing.current || remaining <= 0 || !layout.holdBookingId) return
        changing.current = true
        ++requestVersion.current

        setPurchasing(true)
        setError('')
        setNeedTopUp(false)

        try {
            const booking = await api.purchase(session.id, selectedIds, layout.holdBookingId)

            setSelectedIds([])
            resultRef.current = true
            setResult(booking)
            onPurchased?.()
        } catch (err) {
            const message = err.message || 'Не удалось оформить покупку.'
            const insufficientFunds =
                err.status === 409 && /недостаточно средств/i.test(message)

            if (insufficientFunds) {
                // Удержание сохраняется до серверного срока истечения.
                setNeedTopUp(true)
            } else if (err.status === 404 || err.status === 409) {
                // Места могли занять или сеанс стал недоступен:
                // показываем актуальную схему зала.
                await loadSeats()
                setSelectedIds([])
            }

            setError(message)
        } finally {
            changing.current = false
            setPurchasing(false)
            await loadSeats(true)
        }
    }

    function getSeatTitle(seat) {
        const state = seat.state === 'held'
            ? 'удерживается другим пользователем'
            : seat.isTaken
            ? 'продано'
            : selectedIds.includes(seat.id)
                ? 'выбрано'
                : 'свободно'

        return `Ряд ${seat.rowNumber}, место ${seat.seatNumber} — ` +
            `${seat.seatTypeName}, ${formatMoney(seat.price)} (${state})`
    }

    return (
        <div
            className="booking-overlay"
            onMouseDown={(event) => {
                if (event.target === event.currentTarget && !purchasing) onClose()
            }}
        >
            <section
                className="booking-modal"
                role="dialog"
                aria-modal="true"
                aria-labelledby="booking-title"
            >
                <button
                    className="movie-modal-close"
                    type="button"
                    onClick={onClose}
                    aria-label="Закрыть"
                    disabled={purchasing}
                >
                    ×
                </button>

                <span className="eyebrow">Покупка билетов</span>
                <h2 id="booking-title">{layout?.movieTitle ?? 'Схема зала'}</h2>

                <p className="booking-session-info">
                    {layout && <>{formatDate(layout.startTime)}, {formatTime(layout.startTime)}</>}
                    {' · '}
                    {layout?.hallName ?? session.hallName}
                    {layout?.cinemaName ? ` · ${layout.cinemaName}` : ''}
                </p>

                {loading ? (
                    <p className="booking-message">Загружаем схему зала...</p>
                ) : !layout ? (
                    <div className="booking-message">
                        <p className="admin-error" role="alert">{error}</p>
                        <button
                            className="booking-button-outline"
                            type="button"
                            onClick={loadSeats}
                        >
                            Повторить
                        </button>
                    </div>
                ) : result ? (
                    <div className="booking-result" role="status">
                        <h3>Покупка оформлена!</h3>
                        <p className="booking-result-lead">
                            {result.tickets.length}{' '}
                            {pluralTickets(result.tickets.length)}{' '}
                            на сумму {formatMoney(result.totalAmount)}
                        </p>

                        <ul className="booking-result-list">
                            {result.tickets.map((ticket) => (
                                <li key={ticket.id}>
                                    Ряд {ticket.rowNumber}, место {ticket.seatNumber}
                                    {' — '}
                                    {ticket.seatTypeName}, {formatMoney(ticket.price)}
                                </li>
                            ))}
                        </ul>

                        <p className="booking-result-balance">
                            Остаток на балансе: {formatMoney(result.balance)}
                        </p>
                        <p
                            className={`booking-email-status ${result.emailStatus ?? 'unknown'}`}
                            role="status"
                        >
                            {getEmailStatusMessage(result.emailStatus)}
                        </p>

                        <div className="booking-actions">
                            <button
                                className="booking-button"
                                type="button"
                                onClick={onShowTickets}
                            >
                                Мои билеты
                            </button>

                            <button
                                className="booking-button-outline"
                                type="button"
                                onClick={onClose}
                            >
                                Готово
                            </button>
                        </div>
                    </div>
                ) : (
                    <>
                        {!isBookable && (
                            <p className="admin-error" role="alert">
                                {layout.unavailableReason ||
                                    'Покупка билетов на этот сеанс недоступна.'}
                            </p>
                        )}

                        {!currentUser && isBookable && (
                            <div className="booking-notice">
                                <p>Чтобы купить билет, войдите в аккаунт.</p>
                                <button
                                    className="booking-button"
                                    type="button"
                                    onClick={onRequireAuth}
                                >
                                    Войти
                                </button>
                            </div>
                        )}

                        <div className="booking-screen">Экран</div>

                        <div className="booking-hall">
                            {buildRows(seats).map((row) => (
                                <div
                                    className="booking-row"
                                    key={row.rowNumber}
                                >
                                    <span className="booking-row-number">
                                        {row.rowNumber}
                                    </span>

                                    {row.seats.map((seat) => (
                                        <button
                                            key={seat.id}
                                            type="button"
                                            className={`booking-seat seat-${seatTypeClass(seat.seatTypeName)}${
                                                selectedIds.includes(seat.id)
                                                    ? ' selected'
                                                    : ''
                                            }${seat.state === 'sold' ? ' taken' : ''}${seat.state === 'held' ? ' held' : ''}`}
                                            disabled={!canSelect || seat.isTaken || purchasing || holding}
                                            aria-pressed={selectedIds.includes(seat.id)}
                                            aria-label={getSeatTitle(seat)}
                                            title={getSeatTitle(seat)}
                                            onClick={() => toggleSeat(seat, Date.now())}
                                        >
                                            {seat.seatNumber}
                                        </button>
                                    ))}
                                </div>
                            ))}
                        </div>

                        <div className="booking-legend">
                            <span className="booking-legend-item">
                                <i className="booking-seat-demo" /> свободно
                            </span>
                            <span className="booking-legend-item">
                                <i className="booking-seat-demo selected" /> выбрано
                            </span>
                            <span className="booking-legend-item">
                                <i className="booking-seat-demo taken" /> продано
                            </span>
                            <span className="booking-legend-item"><i className="booking-seat-demo held" /> удерживается</span>
                        </div>

                        <ul className="booking-price-list">
                            {buildSeatTypes(seats).map((type) => (
                                <li key={type.name} className="booking-type-item">
                                    <i
                                        className={`booking-seat-demo seat-${seatTypeClass(type.name)}`}
                                        aria-hidden="true"
                                    />
                                    {type.name} — {formatMoney(type.price)}
                                </li>
                            ))}
                        </ul>

                        {layout.holdBookingId && <p className="booking-hold-timer" role="status">
                            {remaining > 0 ? 'Места удерживаются ещё ' + Math.floor(remaining / 60) + ':' + String(remaining % 60).padStart(2, '0') : 'Удержание истекло. Выберите места заново.'}
                        </p>}
                        {holding && <p role="status">Сохраняем выбор мест…</p>}

                        {error && (
                            <div className="booking-error">
                                <p className="admin-error" role="alert">{error}</p>

                                {needTopUp && (
                                    <button
                                        className="booking-button-outline"
                                        type="button"
                                        onClick={() => onTopUp(layout?.holdBookingId)}
                                    >
                                        Пополнить баланс
                                    </button>
                                )}
                            </div>
                        )}

                        <div className="booking-footer">
                            <div className="booking-total">
                                <span>
                                    {selectedSeats.length === 0
                                        ? 'Места не выбраны'
                                        : `Выбрано мест: ${selectedSeats.length}`}
                                </span>
                                <strong>
                                    {selectedSeats.length > 0
                                        ? `Итого: ${formatMoney(totalKopecks / 100)}`
                                        : ''}
                                </strong>
                            </div>

                            <div className="booking-actions">
                                <button
                                    className="booking-button-outline"
                                    type="button"
                                    onClick={onClose}
                                    disabled={purchasing}
                                >
                                    Отмена
                                </button>

                                {currentUser && (
                                    <button
                                        className="booking-button"
                                        type="button"
                                        onClick={handlePurchase}
                                        disabled={
                                            purchasing || holding || remaining <= 0 ||
                                            !canSelect ||
                                            selectedSeats.length === 0
                                        }
                                    >
                                        {purchasing
                                            ? 'Оформление...'
                                            : selectedSeats.length > 0
                                                ? `Купить за ${formatMoney(totalKopecks / 100)}`
                                                : 'Купить билеты'}
                                    </button>
                                )}
                            </div>
                        </div>
                    </>
                )}
            </section>
        </div>
    )
}

export default BookingModal
