
import { useEffect, useState } from 'react'
import lockBodyScroll from '../utils/bodyScrollLock'
import './Booking.css'

const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

function formatDuration(minutes) {
    const value = Number(minutes)
    if (!Number.isFinite(value) || value <= 0) return 'Не указана'

    const hours = Math.floor(value / 60)
    const remaining = value % 60

    if (!hours) return `${remaining} мин`
    if (!remaining) return `${hours} ч`
    return `${hours} ч ${remaining} мин`
}

function formatSessionDate(value) {
    return new Date(value).toLocaleDateString('ru-RU', {
        weekday: 'long',
        day: 'numeric',
        month: 'long',
    })
}

function formatSessionTime(value) {
    return new Date(value).toLocaleTimeString('ru-RU', {
        hour: '2-digit',
        minute: '2-digit',
    })
}

// onBuy открывает схему зала: гость видит занятые места и цены,
// выбрать места может только вошедший пользователь.
function MovieDetailsModal({ movie, onClose, getMediaUrl, onBuy }) {
    const [sessions, setSessions] = useState([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    useEffect(() => {
        let cancelled = false

        async function loadSessions() {
            setLoading(true)
            setError('')

            try {
                // Сервер отдаёт только будущие активные сеансы этого фильма.
                const response = await fetch(
                    `${API_BASE_URL}/api/Sessions?movieId=${movie.id}`,
                )

                if (!response.ok) {
                    throw new Error('Не удалось загрузить расписание.')
                }

                const data = await response.json()

                if (!cancelled) {
                    const movieSessions = data
                        .filter((session) =>
                            Number(session.movieId) === Number(movie.id) &&
                            session.status?.toLowerCase() === 'active',
                        )
                        .sort(
                            (a, b) =>
                                new Date(a.startTime) - new Date(b.startTime),
                        )

                    setSessions(movieSessions)
                }
            } catch (err) {
                if (!cancelled) {
                    setError(err.message || 'Ошибка загрузки сеансов.')
                }
            } finally {
                if (!cancelled) setLoading(false)
            }
        }

        loadSessions()

        return () => {
            cancelled = true
        }
    }, [movie.id])

    useEffect(() => {
        function handleKeyDown(event) {
            if (event.key === 'Escape') onClose()
        }

        document.addEventListener('keydown', handleKeyDown)
        const unlockScroll = lockBodyScroll()

        return () => {
            document.removeEventListener('keydown', handleKeyDown)
            unlockScroll()
        }
    }, [onClose])

    return (
        <div
            className="movie-modal-overlay"
            onMouseDown={(event) => {
                if (event.target === event.currentTarget) onClose()
            }}
        >
            <section
                className="movie-details-modal"
                role="dialog"
                aria-modal="true"
                aria-labelledby="movie-modal-title"
            >
                <button
                    className="movie-modal-close"
                    type="button"
                    onClick={onClose}
                    aria-label="Закрыть"
                >
                    ×
                </button>

                <div className="movie-modal-content">
                    <div className="movie-modal-poster">
                        {movie.posterUrl ? (
                            <img
                                src={getMediaUrl(movie.posterUrl)}
                                alt={movie.title}
                            />
                        ) : (
                            <div className="movie-modal-no-poster">
                                {movie.title}
                            </div>
                        )}
                    </div>

                    <div className="movie-modal-info">
                        <span className="eyebrow">Информация о фильме</span>
                        <h2 id="movie-modal-title">{movie.title}</h2>

                        {movie.originalTitle &&
                            movie.originalTitle !== movie.title && (
                                <p className="movie-modal-original">
                                    {movie.originalTitle}
                                </p>
                            )}

                        <div className="movie-modal-meta">
                            <span>{movie.ageRating}</span>
                            <span>{movie.releaseYear}</span>
                            <span>{formatDuration(movie.durationMin)}</span>
                            {movie.country && <span>{movie.country}</span>}
                        </div>

                        {movie.description && (
                            <p className="movie-modal-description">
                                {movie.description}
                            </p>
                        )}

                        {movie.director && (
                            <p className="movie-modal-detail">
                                <strong>Режиссёр:</strong> {movie.director}
                            </p>
                        )}

                        {movie.actors && (
                            <p className="movie-modal-detail">
                                <strong>В ролях:</strong> {movie.actors}
                            </p>
                        )}
                    </div>
                </div>

                <div className="movie-modal-sessions">
                    <div className="movie-modal-sessions-heading">
                        <div>
                            <span className="eyebrow">Расписание</span>
                            <h3>Сеансы</h3>
                        </div>
                        <span className="movie-modal-session-count">
                            {sessions.length} шт.
                        </span>
                    </div>

                    {loading ? (
                        <p className="empty-message">Загружаем сеансы...</p>
                    ) : error ? (
                        <p className="admin-error">{error}</p>
                    ) : sessions.length === 0 ? (
                        <p className="empty-message">
                            Сеансы скоро появятся. Загляните позже!
                        </p>
                    ) : (
                        <div className="movie-session-list">
                            {sessions.map((session) => (
                                <article
                                    className="movie-session-item"
                                    key={session.id}
                                >
                                    <div className="movie-session-date">
                                        <strong>
                                            {formatSessionDate(session.startTime)}
                                        </strong>
                                        <span>
                                            {session.hallName || 'Зал'}
                                        </span>
                                    </div>

                                    <div className="movie-session-time">
                                        {formatSessionTime(session.startTime)}
                                    </div>

                                    <div className="movie-session-price">
                                        {Number(session.basePrice).toFixed(2)} BYN
                                    </div>

                                    <button
                                        className="booking-button movie-session-buy"
                                        type="button"
                                        onClick={() => onBuy(session)}
                                    >
                                        Выбрать места
                                    </button>
                                </article>
                            ))}
                        </div>
                    )}
                </div>
            </section>
        </div>
    )
}

export default MovieDetailsModal
