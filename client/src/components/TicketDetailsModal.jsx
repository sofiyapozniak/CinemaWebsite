import { useEffect, useRef, useState } from 'react'
import { api } from '../api'
import lockBodyScroll from '../utils/bodyScrollLock'
import {
    formatDate,
    formatMoney,
    formatTime,
    ticketStatusLabels,
} from '../utils/format'
import './Booking.css'

// Подробности билета. onRefund возвращает текст ошибки или null, если возврат прошёл.
function TicketDetailsModal({ ticket, getMediaUrl, onClose, onRefund, refunding }) {
    const pdfInFlight = useRef(false)
    const emailInFlight = useRef(false)
    const [confirming, setConfirming] = useState(false)
    const [error, setError] = useState('')
    const [qrUrl, setQrUrl] = useState('')
    const [qrLoading, setQrLoading] = useState(true)
    const [qrError, setQrError] = useState('')
    const [qrRetry, setQrRetry] = useState(0)
    const [pdfLoading, setPdfLoading] = useState(false)
    const [pdfError, setPdfError] = useState('')
    const [emailLoading, setEmailLoading] = useState(false)
    const [emailMessage, setEmailMessage] = useState('')
    const [emailError, setEmailError] = useState('')
    const [emailNotConfigured, setEmailNotConfigured] = useState(false)

    useEffect(() => {
        if (ticket.status !== 'active') return
        let active = true
        let objectUrl = ''

        async function loadQrCode() {
            setQrLoading(true)
            setQrError('')
            setQrUrl('')

            try {
                const image = await api.getTicketQrCode(ticket.id)
                if (!active) return
                objectUrl = URL.createObjectURL(image)
                setQrUrl(objectUrl)
            } catch (err) {
                if (active) setQrError(err.message || 'Не удалось загрузить QR-код.')
            } finally {
                if (active) setQrLoading(false)
            }
        }

        loadQrCode()

        return () => {
            active = false
            if (objectUrl) URL.revokeObjectURL(objectUrl)
        }
    }, [ticket.id, ticket.status, qrRetry])

    useEffect(() => {
        function handleKeyDown(event) {
            if (event.key === 'Escape' && !refunding) onClose()
        }

        document.addEventListener('keydown', handleKeyDown)
        const unlockScroll = lockBodyScroll()

        return () => {
            document.removeEventListener('keydown', handleKeyDown)
            unlockScroll()
        }
    }, [onClose, refunding])

    async function handlePdfDownload() {
        if (ticket.status !== 'active' || pdfInFlight.current) return
        pdfInFlight.current = true
        setPdfLoading(true)
        setPdfError('')

        try {
            const pdf = await api.downloadTicketPdf(ticket.id)
            const objectUrl = URL.createObjectURL(pdf)
            const link = document.createElement('a')
            link.href = objectUrl
            link.download = `${ticket.number || `ticket-${ticket.id}`}.pdf`
            document.body.appendChild(link)
            link.click()
            link.remove()
            window.setTimeout(() => URL.revokeObjectURL(objectUrl), 0)
        } catch (err) {
            setPdfError(err.message || 'Не удалось скачать билет.')
        } finally {
            pdfInFlight.current = false
            setPdfLoading(false)
        }
    }

    async function handleEmailSend() {
        if (ticket.status !== 'active' || emailInFlight.current) return
        emailInFlight.current = true
        setEmailLoading(true)
        setEmailMessage('')
        setEmailError('')
        setEmailNotConfigured(false)

        try {
            const data = await api.sendTicketEmail(ticket.id)
            setEmailMessage(data.message || 'Письмо с билетами поставлено в очередь.')
        } catch (err) {
            if (err.data?.emailStatus === 'not_configured') {
                setEmailNotConfigured(true)
            }
            setEmailError(err.message || 'Не удалось отправить письмо.')
        } finally {
            emailInFlight.current = false
            setEmailLoading(false)
        }
    }

    return (
        <div
            className="booking-overlay"
            onMouseDown={(event) => {
                if (event.target === event.currentTarget && !refunding) onClose()
            }}
        >
            <section
                className="booking-modal ticket-modal"
                role="dialog"
                aria-modal="true"
                aria-labelledby="ticket-title"
            >
                <button
                    className="movie-modal-close"
                    type="button"
                    onClick={onClose}
                    aria-label="Закрыть"
                    disabled={refunding}
                >
                    ×
                </button>

                <span className="eyebrow">Билет</span>
                <h2 id="ticket-title">{ticket.movieTitle}</h2>

                <div className="ticket-details">
                    {ticket.posterUrl ? (
                        <img
                            className="ticket-details-poster"
                            src={getMediaUrl(ticket.posterUrl)}
                            alt={ticket.movieTitle}
                        />
                    ) : (
                        <div className="ticket-details-poster ticket-poster-empty" />
                    )}

                    <dl className="ticket-details-list">
                        <div>
                            <dt>Номер билета</dt>
                            <dd className="ticket-number">{ticket.number}</dd>
                        </div>
                        <div>
                            <dt>Дата и время</dt>
                            <dd>
                                {formatDate(ticket.startTime)},{' '}
                                {formatTime(ticket.startTime)}
                            </dd>
                        </div>
                        <div>
                            <dt>Кинотеатр</dt>
                            <dd>
                                {ticket.cinemaName}
                                {ticket.cinemaAddress ? `, ${ticket.cinemaAddress}` : ''}
                            </dd>
                        </div>
                        <div>
                            <dt>Зал, место</dt>
                            <dd>
                                {ticket.hallName}, ряд {ticket.rowNumber},{' '}
                                место {ticket.seatNumber}
                            </dd>
                        </div>
                        <div>
                            <dt>Тип места</dt>
                            <dd>{ticket.seatTypeName}</dd>
                        </div>
                        <div>
                            <dt>Стоимость</dt>
                            <dd>{formatMoney(ticket.price)}</dd>
                        </div>
                        <div>
                            <dt>Статус</dt>
                            <dd>
                                <span className={`ticket-status ${ticket.status}`}>
                                    {ticketStatusLabels[ticket.status] ?? ticket.status}
                                </span>
                            </dd>
                        </div>
                    </dl>
                </div>

                {ticket.status === 'refunded' && <p className="booking-notice" role="status">Билет возвращён. QR-код и PDF недоступны.</p>}
                {ticket.status === 'active' && <>
                <div className="ticket-qr-container" aria-live="polite">
                    {qrLoading ? (
                        <p className="booking-hint">Загружаем QR-код...</p>
                    ) : qrError ? (
                        <div>
                            <p className="profile-error" role="alert">{qrError}</p>
                            <button
                                className="booking-button-outline"
                                type="button"
                                onClick={() => setQrRetry((current) => current + 1)}
                            >
                                Повторить
                            </button>
                        </div>
                    ) : qrUrl ? (
                        <img className="ticket-qr-image" src={qrUrl} alt={`QR-код билета ${ticket.number}`} />
                    ) : null}
                </div>

                <div className="booking-actions ticket-document-actions">
                    <button
                        className="booking-button-outline"
                        type="button"
                        onClick={handlePdfDownload}
                        disabled={pdfLoading}
                    >
                        {pdfLoading ? 'Подготовка PDF...' : 'Скачать PDF'}
                    </button>
                    {ticket.status === 'active' && (
                        <button
                            className="booking-button-outline"
                            type="button"
                            onClick={handleEmailSend}
                            disabled={emailLoading}
                        >
                            {emailLoading ? 'Отправка...' : 'Отправить на email'}
                        </button>
                    )}
                </div>

                </>}
                {pdfError && <p className="profile-error" role="alert">{pdfError}</p>}
                {emailMessage && <p className="profile-success" role="status">{emailMessage}</p>}
                {emailError && (
                    <p className={emailNotConfigured ? 'booking-hint' : 'profile-error'} role="alert">
                        {emailError}
                        {emailNotConfigured && ' Вы можете скачать билет в формате PDF.'}
                    </p>
                )}

                {ticket.canRefund && !confirming && (
                    <div className="booking-actions">
                        <button
                            className="booking-button"
                            type="button"
                            onClick={() => setConfirming(true)}
                        >
                            Вернуть билет
                        </button>
                    </div>
                )}

                {!ticket.canRefund && ticket.refundBlockReason && (
                    <p className="booking-hint">{ticket.refundBlockReason}</p>
                )}

                {confirming && (
                    <div className="booking-confirm">
                        <p>
                            Вернуть билет за {formatMoney(ticket.price)}?
                            Деньги будут зачислены на баланс.
                        </p>

                        {error && (
                            <p className="admin-error" role="alert">{error}</p>
                        )}

                        <div className="booking-actions">
                            <button
                                className="booking-button-outline"
                                type="button"
                                onClick={() => {
                                    setConfirming(false)
                                    setError('')
                                }}
                                disabled={refunding}
                            >
                                Отмена
                            </button>

                            <button
                                className="booking-button"
                                type="button"
                                disabled={refunding}
                                onClick={async () => {
                                    const failure = await onRefund(ticket)

                                    if (failure) setError(failure)
                                    else setConfirming(false)
                                }}
                            >
                                {refunding ? 'Возврат...' : 'Подтвердить возврат'}
                            </button>
                        </div>
                    </div>
                )}
            </section>
        </div>
    )
}

export default TicketDetailsModal
