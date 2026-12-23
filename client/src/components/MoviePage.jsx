import MovieReviews from './MovieReviews'
import { request } from '../api'
import MovieDocuments from './MovieDocuments'
import { useEffect, useState } from 'react'
import './MoviePage.css'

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

// Отдельная страница фильма: постер, сведения, трейлер и сеансы.
// Обработчики ошибок показывают понятные сообщения без технических деталей.
function MoviePage({ movie: initialMovie, getMediaUrl, onClose, onSessions, onBuy, currentUser, onRequireAuth }) {
    const [movie, setMovie] = useState(initialMovie)
    const [movieError, setMovieError] = useState('')
    useEffect(() => {
        let cancelled = false
        request('/api/Movies/' + initialMovie.id).then(data => { if (!cancelled) setMovie(data) })
            .catch(error => { if (!cancelled) setMovieError(error.message) })
        return () => { cancelled = true }
    }, [initialMovie.id])
    const sessionsView = Boolean(initialMovie.sessionsView)
    const [date, setDate] = useState('')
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
                    throw new Error('Не удалось загрузить расписание сеансов.')
                }

                const data = await response.json()

                if (!cancelled) {
                    setSessions(
                        data
                            .filter((session) =>
                                Number(session.movieId) === Number(movie.id) &&
                                session.status?.toLowerCase() === 'active',
                            )
                            .sort(
                                (a, b) =>
                                    new Date(a.startTime) -
                                    new Date(b.startTime),
                            ),
                    )
                }
            } catch (err) {
                if (!cancelled) {
                    setError(err.message || 'Ошибка загрузки сеансов.')
                }
            } finally {
                if (!cancelled) setLoading(false)
            }
        }

        if (sessionsView) loadSessions()

        return () => {
            cancelled = true
        }
    }, [movie.id, sessionsView])

    // Escape возвращает к афише, если не открыта схема зала или вход.
    useEffect(() => {
        function handleKeyDown(event) {
            if (event.key === 'Escape') onClose()
        }

        document.addEventListener('keydown', handleKeyDown)

        return () => {
            document.removeEventListener('keydown', handleKeyDown)
        }
    }, [onClose])

    if (movieError || !movie.title) return <main className="movie-page"><button className="movie-page-back" onClick={onClose}>К афише</button><p role={movieError ? 'alert' : 'status'}>{movieError || 'Загружаем фильм…'}</p></main>

    if (sessionsView) return <main className="movie-page"><button className="movie-page-back" onClick={onClose}>← К фильму</button>
            <section id="movie-sessions" className="movie-page-sessions movie-modal-sessions">
                <div className="movie-modal-sessions-heading">
                    <div>
                        <span className="eyebrow">Расписание</span>
                        <h1>{movie.title} · Выбор сеанса</h1>
                    </div>
                    <span className="movie-modal-session-count">
                        {sessions.length} шт.
                    </span>
                </div>

                {sessions.length > 0 && <label>Дата сеанса <select value={date} onChange={event => setDate(event.target.value)}>
                    <option value="">Все даты</option>
                    {[...new Set(sessions.map(session => session.startTime.slice(0, 10)))].map(day => <option key={day} value={day}>{formatSessionDate(day + 'T12:00:00')}</option>)}
                </select></label>}
                {loading ? (
                    <p className="empty-message">Загружаем сеансы...</p>
                ) : error ? (
                    <p className="admin-error" role="alert">
                        {error}
                    </p>
                ) : sessions.length === 0 ? (
                    <p className="empty-message">
                        Сеансы скоро появятся. Загляните позже!
                    </p>
                ) : (
                    <div className="movie-session-list">
                        {sessions.filter(session => !date || session.startTime.slice(0, 10) === date).map((session) => (
                            <article
                                className="movie-session-item"
                                key={session.id}
                            >
                                <div className="movie-session-date">
                                    <strong>
                                        {formatSessionDate(session.startTime)}
                                    </strong>
                                    <span>{session.hallName || 'Зал'}</span>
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
            </section>
    </main>

    return (
        <main className="movie-page">
            <button
                className="movie-page-back"
                type="button"
                onClick={onClose}
            >
                ← К афише
            </button>

            <section className="movie-page-hero">
                {movie.posterUrl && <img className="movie-page-backdrop" src={getMediaUrl(movie.posterUrl)} alt="" aria-hidden="true" />}
                <div className="movie-page-poster">
                    {movie.posterUrl ? (
                        <img
                            src={getMediaUrl(movie.posterUrl)}
                            alt={movie.title}
                        />
                    ) : (
                        <div className="movie-page-no-poster">
                            {movie.title}
                        </div>
                    )}
                </div>

                <div className="movie-page-info">
                    <h1>{movie.title}</h1>

                    {movie.originalTitle &&
                        movie.originalTitle !== movie.title && (
                            <p className="movie-page-original">
                                {movie.originalTitle}
                            </p>
                        )}

                    <div className="movie-page-meta">
                        <span>{movie.ageRating}</span>
                        <span>{movie.releaseYear}</span>
                        <span>◷ {formatDuration(movie.durationMin)}</span>
                        {movie.country && <span>{movie.country}</span>}
                    </div>

                    {movie.genres?.length > 0 && <p className="movie-genres">{movie.genres.join(' · ')}</p>}
                    <a className="booking-button movie-page-book" href={'/movies/' + movie.id + '/sessions'} onClick={event => { if (!event.ctrlKey && !event.metaKey) { event.preventDefault(); onSessions() } }}>Выбрать сеанс</a>

                </div>
            </section>

            {(movie.description || movie.director || movie.actors) && (
                <section className="movie-page-story" aria-label="О фильме">
                    {movie.description && (
                        <div>
                            <h2>О фильме</h2>
                            <p className="movie-page-description">{movie.description}</p>
                        </div>
                    )}
                    {(movie.director || movie.actors) && (
                        <dl className="movie-page-credits">
                            {movie.director && <div><dt>Режиссёр</dt><dd>{movie.director}</dd></div>}
                            {movie.actors && <div><dt>В ролях</dt><dd>{movie.actors}</dd></div>}
                        </dl>
                    )}
                </section>
            )}

            <MovieDocuments key={movie.id} movieId={movie.id} youtubeId={movie.youtubeTrailerId} legacyTrailer={getMediaUrl(movie.trailerUrl)} />

            <MovieReviews key={movie.id + ':' + (currentUser?.userId || 'guest')} movieId={movie.id} currentUser={currentUser} onRequireAuth={onRequireAuth} />
        </main>
    )
}

export default MoviePage
