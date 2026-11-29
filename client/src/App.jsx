import { useEffect, useState } from 'react'
import AuthModal from './AuthModal'
import './App.css'


const API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '')
const MOVIES_API_URL = `${API_BASE_URL}/api/Movies`
const AUTH_API_URL = `${API_BASE_URL}/api/Auth`

const banners = [
    {
        title: 'Кино начинается здесь',
        description:
            'Открывайте новые истории, выбирайте любимые фильмы и наслаждайтесь просмотром на большом экране.',
        label: 'Добро пожаловать в CinemaWebsite',
    },
    {
        title: 'Время для премьеры',
        description:
            'Самые интересные кинематографические истории ждут вас. Выбирайте фильм для следующего вечера.',
        label: 'Новые впечатления каждый день',
    },
    {
        title: 'Ваш вечер. Ваше кино.',
        description:
            'Собирайте близких, выбирайте фильм и проводите время за любимым занятием.',
        label: 'CinemaWebsite',
    },
]


function formatDuration(minutes) {
    const hours = Math.floor(minutes / 60)
    const remainingMinutes = minutes % 60

    if (hours === 0) return `${remainingMinutes} мин`
    if (remainingMinutes === 0) return `${hours} ч`

    return `${hours} ч ${remainingMinutes} мин`
}

function App() {
    const [movies, setMovies] = useState([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    const [activeTab, setActiveTab] = useState('all')
    const [bannerIndex, setBannerIndex] = useState(0)
    const [searchOpen, setSearchOpen] = useState(false)
    const [search, setSearch] = useState('')

    const [authOpen, setAuthOpen] = useState(false)
    const [currentUser, setCurrentUser] = useState(null)

    useEffect(() => {
        async function loadMovies() {
            try {
                setLoading(true)
                setError('')

                const response = await fetch(MOVIES_API_URL)

                if (!response.ok) {
                    throw new Error(`Ошибка сервера: ${response.status}`)
                }

                const data = await response.json()
                setMovies(data)
            } catch (err) {
                console.error('Ошибка загрузки фильмов:', err)
                setError(
                    'Не удалось загрузить фильмы. Проверьте, запущен ли сервер API.',
                )
            } finally {
                setLoading(false)
            }
        }

        loadMovies()
    }, [])


    useEffect(() => {
        async function restoreSession() {
            const token = localStorage.getItem('accessToken')

            if (!token) {
                return
            }

            try {
                const response = await fetch(`${AUTH_API_URL}/me`, {
                    headers: {
                        Authorization: `Bearer ${token}`,
                    },
                })

                if (response.ok) {
                    const user = await response.json()
                    setCurrentUser(user)
                } else if (response.status === 401 || response.status === 403) {
                    localStorage.removeItem('accessToken')
                }
            } catch (error) {
                console.error('Ошибка восстановления авторизации:', error)
            }
        }

        restoreSession()
    }, [])


    const visibleMovies = movies.filter((movie) => {
        const matchesTab =
            activeTab === 'all' ||
            (activeTab === 'premiere' && movie.releaseYear === 2026)

        const matchesSearch = movie.title
            .toLowerCase()
            .includes(search.toLowerCase())

        return matchesTab && matchesSearch
    })

    const currentBanner = banners[bannerIndex]

    function changeBanner(direction) {
        setBannerIndex(
            (current) => (current + direction + banners.length) % banners.length,
        )
    }

    return (
        <div className="site">
            <header className="header">
                <a className="logo" href="#" aria-label="CinemaWebsite — главная">
                    cin<span>ema</span>
                </a>

                <nav className="navigation">
                    <a href="#afisha">Афиша</a>
                    <a href="#about">О проекте</a>
                </nav>

                <div className="header-actions">
                    <button
                        className="icon-button"
                        type="button"
                        aria-label="Поиск"
                        onClick={() => setSearchOpen(!searchOpen)}
                    >
                        <svg viewBox="0 0 24 24" aria-hidden="true">
                            <circle cx="10.8" cy="10.8" r="6.8" />
                            <path d="m16 16 5 5" />
                        </svg>
                    </button>

                    {currentUser ? (
                        <div className="user-actions">
                            <span className="user-email">{currentUser.email}</span>
                            <button
                                className="login-button"
                                type="button"
                                onClick={() => {
                                    localStorage.removeItem('accessToken')
                                    setCurrentUser(null)
                                }}
                            >
                                Выйти
                            </button>
                        </div>
                    ) : (
                        <button
                            className="login-button"
                            type="button"
                                onClick={() => setAuthOpen(true)}                    >
                            <svg viewBox="0 0 24 24" aria-hidden="true">
                                <circle cx="12" cy="8" r="3.5" />
                                <path d="M5 20c.5-4 3-6 7-6s6.5 2 7 6" />
                                <circle cx="12" cy="12" r="10" />
                            </svg>
                            <span>Войти</span>
                        </button>
                    )}
                </div>
            </header>

            {searchOpen && (
                <div className="search-panel">
                    <input
                        type="search"
                        placeholder="Найти фильм..."
                        value={search}
                        onChange={(event) => setSearch(event.target.value)}
                        autoFocus
                    />
                    <button type="button" onClick={() => setSearchOpen(false)}>
                        Закрыть
                    </button>
                </div>
            )}

            <main>
                <section className="hero">
                    <div className={`hero-background hero-background-${bannerIndex}`} />

                    <div className="hero-content">
                        <span className="eyebrow">{currentBanner.label}</span>
                        <h1>{currentBanner.title}</h1>
                        <p>{currentBanner.description}</p>
                        <a href="#afisha" className="hero-button">
                            Смотреть афишу <span>→</span>
                        </a>
                    </div>

                    <button
                        className="banner-arrow banner-arrow-left"
                        onClick={() => changeBanner(-1)}
                        aria-label="Предыдущий баннер"
                    >
                        ‹
                    </button>

                    <button
                        className="banner-arrow banner-arrow-right"
                        onClick={() => changeBanner(1)}
                        aria-label="Следующий баннер"
                    >
                        ›
                    </button>

                    <div className="banner-dots">
                        {banners.map((banner, index) => (
                            <button
                                key={banner.title}
                                className={index === bannerIndex ? 'active' : ''}
                                onClick={() => setBannerIndex(index)}
                                aria-label={`Баннер ${index + 1}`}
                            />
                        ))}
                    </div>
                </section>

                <section className="movies-section" id="afisha">
                    <div className="section-heading">
                        <div>
                            <span className="eyebrow">Выбирайте и смотрите</span>
                            <h2>Афиша</h2>
                        </div>
                        <a href="#afisha" className="all-link">
                            Вся афиша <span>→</span>
                        </a>
                    </div>

                    <div className="movie-toolbar">
                        <div className="movie-tabs">
                            <button
                                className={activeTab === 'all' ? 'active' : ''}
                                onClick={() => setActiveTab('all')}
                            >
                                Все
                            </button>
                            <button
                                className={activeTab === 'premiere' ? 'active' : ''}
                                onClick={() => setActiveTab('premiere')}
                            >
                                Премьеры
                            </button>
                        </div>
                    </div>

                    <div className="movie-list">
                        {loading ? (
                            <p className="empty-message">Загружаем фильмы...</p>
                        ) : error ? (
                            <p className="empty-message">{error}</p>
                        ) : visibleMovies.length > 0 ? (
                                    visibleMovies.map((movie) => (
                                <article className="movie-card" key={movie.id}>
                                    <div className="movie-poster">
                                        {movie.posterUrl && (
                                            <img
                                                className="poster-image"
                                                src={movie.posterUrl}
                                                alt={movie.title}
                                            />
                                        )}

                                        <div className="poster-top">
                                            <span>{movie.ageRating}</span>
                                            {movie.releaseYear === 2026 && (
                                                <span className="premiere-label">
                                                    Премьера
                                                </span>
                                            )}
                                        </div>

                                        {!movie.posterUrl && (
                                            <div className="poster-title">
                                                {movie.title}
                                            </div>
                                        )}
                                    </div>

                                    <div className="movie-info">
                                        <h3>{movie.title}</h3>
                                        <p className="movie-genres">
                                            {movie.country || 'Страна не указана'}
                                        </p>
                                        <div className="movie-meta">
                                            <span>
                                                ◷ {formatDuration(movie.durationMin)}
                                            </span>
                                            <span>{movie.releaseYear}</span>
                                        </div>
                                    </div>
                                </article>
                            ))
                        ) : (
                            <p className="empty-message">Фильмы не найдены.</p>
                        )}
                    </div>
                </section>

                <section className="about-section" id="about">
                    <div>
                        <span className="eyebrow">CinemaWebsite</span>
                        <h2>Больше, чем просто кино</h2>
                    </div>
                    <p>
                        Выбирайте фильмы, знакомьтесь с расписанием сеансов
                        и планируйте свой следующий поход в кино.
                    </p>
                </section>
            </main>

            <footer className="footer">
                <a className="logo" href="#">
                    cin<span>ema</span>
                </a>
                <p>© 2026 CinemaWebsite</p>
            </footer>
            {authOpen && (
                <AuthModal
                    onClose={() => setAuthOpen(false)}
                    onAuthenticated={(user) => setCurrentUser(user)}
                />
            )}
        </div>
    )
}

export default App
