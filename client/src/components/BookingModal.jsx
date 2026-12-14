import { useCallback, useEffect, useState } from 'react'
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

function BookingModal({
    session,
    currentUser,
    onClose,
    onRequireAuth,
    onShowTickets,
    onTopUp,
}) {
    const [layout, setLayout] = useState(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [needTopUp, setNeedTopUp] = useState(false)
    const [selectedIds, setSelectedIds] = useState([])
    const [purchasing, setPurchasing] = useState(false)
    const [result, setResult] = useState(null)

    const loadSeats = useCallback(async () => {
        setLoading(true)
        setError('')

        try {
            setLayout(await api.getSessionSeats(session.id))
        } catch (err) {
            setError(err.message || 'Не удалось загрузить схему зала.')
        } finally {
            setLoading(false)
        }
    }, [session.id])

    // Загрузка запускается отложенно, чтобы не вызывать setState прямо в эффекте.
    useEffect(() => {
        Promise.resolve().then(() => {
            loadSeats()
        })
    }, [loadSeats])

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

    function toggleSeat(seat) {
        if (!canSelect || seat.isTaken) return

        setNeedTopUp(false)
        setSelectedIds((current) =>
            current.includes(seat.id)
                ? current.filter((id) => id !== seat.id)
                : [...current, seat.id],
        )
    }

    async function handlePurchase() {
        if (selectedIds.length === 0 || purchasing) return

        setPurchasing(true)
        setError('')
        setNeedTopUp(false)

        try {
            const booking = await api.purchase(session.id, selectedIds)

            setSelectedIds([])
            setResult(booking)
        } catch (err) {
            const message = err.message || 'Не удалось оформить покупку.'
            const insufficientFunds =
                err.status === 409 && /недостаточно средств/i.test(message)

            if (insufficientFunds) {
                // Места остаются свободными, поэтому выбор сохраняем.
                setNeedTopUp(true)
            } else if (err.status === 404 || err.status === 409) {
                // Места могли занять или сеанс стал недоступен:
                // показываем актуальную схему зала.
                await loadSeats()
                setSelectedIds([])
            }

            setError(message)
        } finally {
            setPurchasing(false)
        }
    }

    function getSeatTitle(seat) {
        const state = seat.isTaken
            ? 'занято'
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
                    {formatDate(session.startTime)}, {formatTime(session.startTime)}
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

                        <div className="booking-legend">
                            <span className="booking-legend-item">
                                <i className="booking-seat-demo" /> свободно
                            </span>
                            <span className="booking-legend-item">
                                <i className="booking-seat-demo selected" /> выбрано
                            </span>
                            <span className="booking-legend-item">
                                <i className="booking-seat-demo taken" /> занято
                            </span>
                        </div>

                        <ul className="booking-price-list">
                            {buildSeatTypes(seats).map((type) => (
                                <li key={type.name}>
                                    {type.name} — {formatMoney(type.price)}
                                </li>
                            ))}
                        </ul>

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
                                            className={`booking-seat${
                                                selectedIds.includes(seat.id)
                                                    ? ' selected'
                                                    : ''
                                            }${seat.isTaken ? ' taken' : ''}`}
                                            disabled={seat.isTaken || purchasing}
                                            aria-pressed={selectedIds.includes(seat.id)}
                                            aria-label={getSeatTitle(seat)}
                                            title={getSeatTitle(seat)}
                                            onClick={() => toggleSeat(seat)}
                                        >
                                            {seat.seatNumber}
                                        </button>
                                    ))}
                                </div>
                            ))}
                        </div>

                        {error && (
                            <div className="booking-error">
                                <p className="admin-error" role="alert">{error}</p>

                                {needTopUp && (
                                    <button
                                        className="booking-button-outline"
                                        type="button"
                                        onClick={onTopUp}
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
                                            purchasing ||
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
