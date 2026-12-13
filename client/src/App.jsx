import { useEffect, useState } from 'react'
import AuthModal from './AuthModal'
import AdminUsers from './components/AdminUsers'
import Profile from './components/Profile'
import './App.css'
import AdminSessions from './components/AdminSessions'
import MovieDetailsModal from './components/MovieDetailsModal'
import BookingModal from './components/BookingModal'
import TicketVerificationPage from './components/TicketVerificationPage'
import { UNAUTHORIZED_EVENT } from './api'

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

const emptyMovie = {
    title: '',
    originalTitle: '',
    description: '',
    durationMin: '',
    releaseYear: '',
    country: '',
    director: '',
    ageRating: '0+',
    actors: '',
    posterUrl: '',
    trailerUrl: '',
    posterFile: null,
    trailerFile: null,
    rentalStart: '',
    rentalEnd: '',
}

function getMediaUrl(url) {
    if (!url) return ''

    if (url.startsWith('http://') || url.startsWith('https://')) {
        return url
    }

    return `${API_BASE_URL}${url.startsWith('/') ? '' : '/'}${url}`
}

function formatDuration(minutes) {
    const value = Number(minutes)

    if (!Number.isFinite(value) || value <= 0) return 'Не указана'

    const hours = Math.floor(value / 60)
    const remainingMinutes = value % 60

    if (hours === 0) return `${remainingMinutes} мин`
    if (remainingMinutes === 0) return `${hours} ч`

    return `${hours} ч ${remainingMinutes} мин`
}

// Сервер возвращает ошибки валидации либо массивом объектов { field, message },
// либо словарём «поле: список сообщений».
function getErrorMessages(errors) {
    const items = Array.isArray(errors)
        ? errors
        : Object.values(errors ?? {}).flat()

    return items
        .map((item) => (typeof item === 'string' ? item : item?.message))
        .filter(Boolean)
}

function mapMovieToForm(movie) {
    return {
        title: movie.title ?? '',
        originalTitle: movie.originalTitle ?? '',
        description: movie.description ?? '',
        durationMin: movie.durationMin ?? '',
        releaseYear: movie.releaseYear ?? '',
        country: movie.country ?? '',
        director: movie.director ?? '',
        ageRating: movie.ageRating ?? '0+',
        actors: movie.actors ?? '',
        posterUrl: movie.posterUrl ?? '',
        trailerUrl: movie.trailerUrl ?? '',
        posterFile: null,
        trailerFile: null,
        rentalStart: movie.rentalStart?.slice(0, 10) ?? '',
        rentalEnd: movie.rentalEnd?.slice(0, 10) ?? '',
    }
}

function App() {
    const [movies, setMovies] = useState([])
    const [selectedMovie, setSelectedMovie] = useState(null)
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')

    const [activeTab, setActiveTab] = useState('all')
    const [bannerIndex, setBannerIndex] = useState(0)
    const [searchOpen, setSearchOpen] = useState(false)
    const [search, setSearch] = useState('')

    const [authOpen, setAuthOpen] = useState(false)
    const [currentUser, setCurrentUser] = useState(null)
    const [profileOpen, setProfileOpen] = useState(false)

    const [adminOpen, setAdminOpen] = useState(false)
    const [adminSection, setAdminSection] = useState('movies')
    const [formTarget, setFormTarget] = useState(null)
    const [movieForm, setMovieForm] = useState(emptyMovie)
    const [initialMovieForm, setInitialMovieForm] = useState(emptyMovie)

    const [savingMovie, setSavingMovie] = useState(false)
    const [adminError, setAdminError] = useState('')
    const [adminMessage, setAdminMessage] = useState('')

    const [pendingTarget, setPendingTarget] = useState(null)
    const [unsavedDialogOpen, setUnsavedDialogOpen] = useState(false)

    // Сеанс, для которого открыта покупка билетов
    const [bookingSession, setBookingSession] = useState(null)

    const isAdmin = currentUser?.role === 'admin'
    const editingMovie = formTarget?.type === 'edit' ? formTarget.movie : null
    const showCreateForm = formTarget?.type === 'create'

    const isDirty =
        formTarget !== null &&
        JSON.stringify({
            ...movieForm,
            posterFile: movieForm.posterFile?.name ?? '',
            trailerFile: movieForm.trailerFile?.name ?? '',
        }) !==
        JSON.stringify({
            ...initialMovieForm,
            posterFile: initialMovieForm.posterFile?.name ?? '',
            trailerFile: initialMovieForm.trailerFile?.name ?? '',
        })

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
            return true
        } catch (err) {
            console.error('Ошибка загрузки фильмов:', err)
            setError(
                'Не удалось загрузить фильмы. Проверьте, запущен ли сервер API.',
            )
            return false
        } finally {
            setLoading(false)
        }
    }

    useEffect(() => {
        async function fetchMovies() {
            try {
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

        fetchMovies()
    }, [])

    useEffect(() => {
        async function restoreSession() {
            const token = localStorage.getItem('accessToken')

            if (!token) return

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
            } catch (err) {
                console.error('Ошибка восстановления авторизации:', err)
            }
        }

        restoreSession()
    }, [])

    // Если токен больше недействителен, интерфейс возвращается в режим гостя.
    useEffect(() => {
        function handleUnauthorized() {
            setCurrentUser(null)
        }

        window.addEventListener(UNAUTHORIZED_EVENT, handleUnauthorized)

        return () => {
            window.removeEventListener(UNAUTHORIZED_EVENT, handleUnauthorized)
        }
    }, [])

    // Предупреждение браузера при обновлении или закрытии страницы.
    useEffect(() => {
        if (!isDirty) return

        function handleBeforeUnload(event) {
            event.preventDefault()
            event.returnValue = ''
        }

        window.addEventListener('beforeunload', handleBeforeUnload)

        return () => {
            window.removeEventListener('beforeunload', handleBeforeUnload)
        }
    }, [isDirty])

    const visibleMovies = movies.filter((movie) => {
        const matchesTab =
            activeTab === 'all' ||
            (activeTab === 'premiere' && movie.releaseYear === 2026)

        const matchesSearch = (movie.title ?? '')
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

    function getTargetKey(target) {
        if (!target) return 'none'
        if (target.type === 'create') return 'create'
        if (target.type === 'edit') return `edit-${target.movie.id}`
        return target.type
    }

    function openTarget(target) {
        if (target?.type === 'create') {
            setFormTarget(target)
            setMovieForm({ ...emptyMovie })
            setInitialMovieForm({ ...emptyMovie })
        } else if (target?.type === 'edit') {
            const formValues = mapMovieToForm(target.movie)

            setFormTarget(target)
            setMovieForm(formValues)
            setInitialMovieForm({ ...formValues })
        } else {
            setFormTarget(null)
            setMovieForm({ ...emptyMovie })
            setInitialMovieForm({ ...emptyMovie })
        }

        setAdminError('')
        setAdminMessage('')
        setPendingTarget(null)
        setUnsavedDialogOpen(false)
    }

    function requestTarget(target) {
        if (savingMovie) return

        if (getTargetKey(formTarget) === getTargetKey(target)) return

        if (formTarget && isDirty) {
            setPendingTarget(target)
            setUnsavedDialogOpen(true)
            return
        }

        openTarget(target)
    }

    function openCreateMovie() {
        requestTarget({ type: 'create' })
    }

    function openEditMovie(movie) {
        requestTarget({ type: 'edit', movie })
    }

    function updateMovieField(event) {
        const { name, value, type, files } = event.target

        const fieldValue =
            type === 'file'
                ? files?.[0] ?? null
                : value

        setMovieForm((current) => ({
            ...current,
            [name]: fieldValue,
        }))
    }

    async function saveCurrentMovie() {
        if (!formTarget || savingMovie) return false

        setAdminError('')
        setAdminMessage('')

        const token = localStorage.getItem('accessToken')

        if (!token) {
            setAdminError('Необходимо войти в аккаунт администратора.')
            return false
        }

        if (!movieForm.title.trim()) {
            setAdminError('Введите название фильма.')
            return false
        }

        if (!movieForm.durationMin || Number(movieForm.durationMin) < 1) {
            setAdminError('Укажите корректную длительность фильма.')
            return false
        }

        if (
            movieForm.releaseYear &&
            (Number(movieForm.releaseYear) < 1888 ||
                Number(movieForm.releaseYear) > 2100)
        ) {
            setAdminError('Год выпуска должен быть от 1888 до 2100.')
            return false
        }

        if (!movieForm.rentalStart || !movieForm.rentalEnd) {
            setAdminError('Укажите начало и конец проката фильма.')
            return false
        }

        if (movieForm.rentalEnd < movieForm.rentalStart) {
            setAdminError('Конец проката не может быть раньше его начала.')
            return false
        }

        const isEditing = formTarget.type === 'edit'

        if (!isEditing && !movieForm.posterFile) {
            setAdminError('Выберите постер фильма.')
            return false
        }

        const formData = new FormData()

        formData.append('title', movieForm.title.trim())
        formData.append('originalTitle', movieForm.originalTitle.trim())
        formData.append('description', movieForm.description.trim())
        formData.append('durationMin', String(Number(movieForm.durationMin)))
        formData.append('releaseYear', movieForm.releaseYear)
        formData.append('country', movieForm.country.trim())
        formData.append('director', movieForm.director.trim())
        formData.append('ageRating', movieForm.ageRating.trim())
        formData.append('actors', movieForm.actors.trim())
        formData.append('rentalStart', movieForm.rentalStart)
        formData.append('rentalEnd', movieForm.rentalEnd)

        if (movieForm.posterFile) {
            formData.append('poster', movieForm.posterFile)
        }

        if (movieForm.trailerFile) {
            formData.append('trailer', movieForm.trailerFile)
        }

        setSavingMovie(true)

        try {
            const response = await fetch(
                isEditing
                    ? `${MOVIES_API_URL}/${formTarget.movie.id}`
                    : MOVIES_API_URL,
                {
                    method: isEditing ? 'PUT' : 'POST',
                    headers: {
                        Authorization: `Bearer ${token}`,
                    },
                    body: formData,
                },
            )

            const responseData = await response.json().catch(() => null)

            if (!response.ok) {
                if (response.status === 401 || response.status === 403) {
                    throw new Error(
                        'Нет доступа. Проверьте, что вы вошли именно как администратор.',
                    )
                }

                const validationErrors = getErrorMessages(responseData?.errors).join(' ')

                throw new Error(
                    validationErrors ||
                    responseData?.message ||
                    responseData?.detail ||
                    responseData?.title ||
                    'Не удалось сохранить фильм. Проверьте введённые данные.',
                )
            }

            const refreshed = await loadMovies()

            setAdminMessage(
                isEditing
                    ? refreshed
                        ? 'Изменения фильма сохранены.'
                        : 'Фильм сохранён, но список не удалось обновить.'
                    : refreshed
                        ? 'Фильм успешно добавлен.'
                        : 'Фильм добавлен, но список не удалось обновить.',
            )

            return true
        } catch (err) {
            setAdminError(
                err.message || 'Произошла ошибка при сохранении фильма.',
            )
            return false
        } finally {
            setSavingMovie(false)
        }
    }

    async function handleMovieSubmit(event) {
        event.preventDefault()

        const saved = await saveCurrentMovie()

        if (saved) {
            openTarget(null)
        }
    }


    function discardAndContinue() {
        openTarget(pendingTarget)
    }

    function cancelUnsavedDialog() {
        setPendingTarget(null)
        setUnsavedDialogOpen(false)
    }

   function logout() {
    localStorage.removeItem('accessToken')
    setCurrentUser(null)
    setAdminOpen(false)
    setProfileOpen(false)
    openTarget(null)
}

    // Ведёт в личный кабинет из схемы зала, закрывая её и окно фильма.
    function openProfile() {
        setBookingSession(null)
        setSelectedMovie(null)
        setProfileOpen(true)
    }

    function toggleAdmin() {
        if (savingMovie) return

        if (adminOpen && formTarget && isDirty) {
            setPendingTarget({ type: 'leave-admin' })
            setUnsavedDialogOpen(true)
            return
        }

        setAdminOpen((current) => !current)
        openTarget(null)
        setAdminError('')
        setAdminMessage('')
    }

    function applyPendingAction(target) {
        if (target?.type === 'leave-admin') {
            setAdminOpen(false)
            openTarget(null)
            return
        }

        if (target?.type === 'logout') {
            logout()
            return
        }

        if (target?.type === 'open-search') {
            setAdminOpen(false)
            openTarget(null)
            setSearchOpen(true)
            return
        }

        if (target?.type === 'open-profile') {
            setAdminOpen(false)
            openTarget(null)
            setProfileOpen(true)
            return
        }

        openTarget(target)
    }


    async function saveAndFinishPendingAction() {
        if (savingMovie) return

        const target = pendingTarget
        const saved = await saveCurrentMovie()

        if (saved) {
            applyPendingAction(target)
        }
    }

    const verificationParams = new URLSearchParams(window.location.search)
    const ticketNumber = verificationParams.get('ticket')
    const ticketCode = verificationParams.get('code')

    if (ticketNumber || ticketCode) {
        return (
            <TicketVerificationPage
                number={ticketNumber ?? ''}
                code={ticketCode ?? ''}
            />
        )
    }

    return (
        <div className="site">
            <header className="header">
                <a
                    className="logo"
                    href="#"
                    aria-label="CinemaWebsite — главная"
                    onClick={() => {
                        if (profileOpen) {
                            setProfileOpen(false)
                            return
                        }

                        if (!adminOpen) return
                        toggleAdmin()
                    }}
                >
                    cin<span>ema</span>
                </a>
<nav className="navigation">
    <a
        href="#afisha"
        onClick={() => {
            window.scrollTo({ top: 0, behavior: 'smooth' })
            if (adminOpen) toggleAdmin()
        }}
    >
        Афиша
    </a>
    <a
        href="#about"
        onClick={() => {
            window.scrollTo({ top: 0, behavior: 'smooth' })
            if (adminOpen) toggleAdmin()
        }}
    >
        О проекте
    </a>
</nav>

                <div className="header-actions">
                    <button
                        className="icon-button"
                        type="button"
                        aria-label="Поиск"
                        onClick={() => {
                            if (adminOpen && formTarget && isDirty) {
                                setPendingTarget({ type: 'open-search' })
                                setUnsavedDialogOpen(true)
                                return
                            }

                            if (adminOpen) {
                                setAdminOpen(false)
                                openTarget(null)
                            }

                            setSearchOpen((current) => !current)
                        }}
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
                                        if (adminOpen && formTarget && isDirty) {
                                            setPendingTarget({ type: 'open-profile' })
                                            setUnsavedDialogOpen(true)
                                            return
                                        }

                                        setAdminOpen(false)
                                        openTarget(null)
                                        setProfileOpen(true)
                                    }}
                                >
                                    Личный кабинет
                                </button>

                            {isAdmin && (
                                <button
                                    className="login-button admin-toggle"
                                    type="button"
                                    onClick={toggleAdmin}
                                >
                                    {adminOpen ? 'На сайт' : 'Админ-панель'}
                                </button>
                            )}

                            <button
                                className="login-button"
                                type="button"
                                onClick={() => {
                                    if (formTarget && isDirty) {
                                        setPendingTarget({ type: 'logout' })
                                        setUnsavedDialogOpen(true)
                                        return
                                    }

                                    logout()
                                }}
                            >
                                Выйти
                            </button>
                        </div>
                    ) : (
                        <button
                            className="login-button"
                            type="button"
                            onClick={() => setAuthOpen(true)}
                        >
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

            {searchOpen && !adminOpen && (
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


            {adminOpen && isAdmin ? (
                <main className="admin-page">
                    <div className="admin-heading">
                        <div>
                            <span className="eyebrow">CinemaWebsite</span>
                            <h1>
                                {adminSection === 'movies'
                                    ? 'Управление фильмами'
                                    : adminSection === 'sessions'
                                        ? 'Управление сеансами'
                                        : 'Управление пользователями'}
                            </h1>
                            <p>
                                {adminSection === 'movies'
                                    ? 'Добавляйте новые фильмы и редактируйте информацию о них.'
                                    : adminSection === 'sessions'
                                        ? 'Создавайте расписание, изменяйте и отменяйте сеансы.'
                                        : 'Просматривайте пользователей и управляйте доступом к аккаунтам.'}
                            </p>
                        </div>

                        {adminSection === 'movies' && (
                            <button
                                className="admin-primary-button"
                                type="button"
                                onClick={openCreateMovie}
                                disabled={savingMovie}
                            >
                                + Добавить фильм
                            </button>
                        )}
                    </div>

                    <div className="admin-section-tabs">
                        <button
                            type="button"
                            className={adminSection === 'movies' ? 'active' : ''}
                            onClick={() => setAdminSection('movies')}
                            disabled={formTarget !== null}
                        >
                            Фильмы
                        </button>

                        <button
                            type="button"
                            className={adminSection === 'sessions' ? 'active' : ''}
                            onClick={() => setAdminSection('sessions')}
                            disabled={formTarget !== null}
                        >
                            Сеансы
                        </button>

                        <button
                            type="button"
                            className={adminSection === 'users' ? 'active' : ''}
                            onClick={() => setAdminSection('users')}
                            disabled={formTarget !== null}
                        >
                            Пользователи
                        </button>
                    </div>

                    {adminMessage && (
                        <p className="admin-success" role="status">
                            {adminMessage}
                        </p>
                    )}

                    {adminError && (
                        <p className="admin-error" role="alert">
                            {adminError}
                        </p>
                    )}

                    {adminSection === 'movies' ? (
                        <>
                            {showCreateForm && (
                                <section className="admin-form-section admin-create-form">
                                    <div className="admin-form-heading">
                                        <h2>Новый фильм</h2>
                                    </div>

                                    <MovieForm
                                        movieForm={movieForm}
                                        updateMovieField={updateMovieField}
                                        handleMovieSubmit={handleMovieSubmit}
                                        savingMovie={savingMovie}
                                        isEditing={false}
                                        onCancel={() => requestTarget(null)}
                                    />
                                </section>
                            )}

                            <section className="admin-movies-section">
                                <div className="admin-list-heading">
                                    <h2>Фильмы в каталоге</h2>
                                    <span>{movies.length} шт.</span>
                                </div>

                                {loading ? (
                                    <p className="empty-message">Загружаем фильмы...</p>
                                ) : error ? (
                                    <p className="admin-error">{error}</p>
                                ) : movies.length === 0 ? (
                                    <p className="empty-message">Фильмов пока нет.</p>
                                ) : (
                                    <div className="admin-movie-list">
                                        {movies.map((movie) => {
                                            const isThisMovieEditing =
                                                editingMovie?.id === movie.id

                                            return (
                                                <div className="admin-movie-item" key={movie.id}>
                                                    <article className="admin-movie-row">
                                                        <div className="admin-movie-poster">
                                                            {movie.posterUrl ? (
                                                                <img
                                                                    src={getMediaUrl(movie.posterUrl)}
                                                                    alt={movie.title}
                                                                />
                                                            ) : (
                                                                <span>Нет постера</span>
                                                            )}
                                                        </div>

                                                        <div className="admin-movie-details">
                                                            <h3>{movie.title}</h3>
                                                            <p>
                                                                {movie.releaseYear || 'Год не указан'}
                                                                {' · '}
                                                                {formatDuration(movie.durationMin)}
                                                                {' · '}
                                                                {movie.ageRating}
                                                            </p>
                                                        </div>

                                                        <button
                                                            className="admin-edit-button"
                                                            type="button"
                                                            onClick={() => openEditMovie(movie)}
                                                            disabled={savingMovie}
                                                        >
                                                            {isThisMovieEditing
                                                                ? 'Редактируется'
                                                                : 'Редактировать'}
                                                        </button>
                                                    </article>

                                                    {isThisMovieEditing && (
                                                        <section className="admin-form-section admin-inline-form">
                                                            <div className="admin-form-heading">
                                                                <h2>
                                                                    Редактирование: {movie.title}
                                                                </h2>
                                                            </div>

                                                            <MovieForm
                                                                movieForm={movieForm}
                                                                updateMovieField={updateMovieField}
                                                                handleMovieSubmit={handleMovieSubmit}
                                                                savingMovie={savingMovie}
                                                                isEditing
                                                                onCancel={() => requestTarget(null)}
                                                            />
                                                        </section>
                                                    )}
                                                </div>
                                            )
                                        })}
                                    </div>
                                )}
                            </section>
                        </>
                    ) : adminSection === 'sessions' ? (
                        <AdminSessions movies={movies} />
                    ) : (
                        <AdminUsers />
                    )}
                </main>
            ) : profileOpen && currentUser ? (

                <Profile onBack={() => setProfileOpen(false)} />
            ) : (
                <main>
                    <section className="hero">
                        <div
                            className={`hero-background hero-background-${bannerIndex}`}
                        />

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
                                    <article
                                        className="movie-card"
                                        key={movie.id}
                                        role="button"
                                        tabIndex={0}
                                        onClick={() => setSelectedMovie(movie)}
                                        onKeyDown={(event) => {
                                            if (event.key === 'Enter' || event.key === ' ') {
                                                event.preventDefault()
                                                setSelectedMovie(movie)
                                            }
                                        }}
                                        aria-label={`Подробнее о фильме ${movie.title}`}
                                    >
                                        <div className="movie-poster">
                                            {movie.posterUrl && (
                                                <img
                                                    className="poster-image"
                                                    src={getMediaUrl(movie.posterUrl)}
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
            )}

            <footer className="footer">
                <a className="logo" href="#">
                    cin<span>ema</span>
                </a>
                <p>© 2026 CinemaWebsite</p>
            </footer>

            {unsavedDialogOpen && (
                <div className="admin-dialog-overlay">
                    <section
                        className="admin-unsaved-dialog"
                        role="dialog"
                        aria-modal="true"
                        aria-labelledby="unsaved-dialog-title"
                    >
                        <h2 id="unsaved-dialog-title">
                            Несохранённые изменения
                        </h2>

                        <p>
                            У вас есть несохранённые изменения. Что хотите сделать?
                        </p>

                        <div className="admin-dialog-actions">
                            <button
                                className="admin-primary-button"
                                type="button"
                                onClick={saveAndFinishPendingAction}
                                disabled={savingMovie}
                            >
                                {savingMovie ? 'Сохранение...' : 'Сохранить изменения'}
                            </button>

                            <button
                                className="admin-danger-button"
                                type="button"
                                onClick={discardAndContinue}
                                disabled={savingMovie}
                            >
                                Не сохранять
                            </button>

                            <button
                                className="admin-secondary-button"
                                type="button"
                                onClick={cancelUnsavedDialog}
                                disabled={savingMovie}
                            >
                                Вернуться к редактированию
                            </button>
                        </div>
                    </section>
                </div>
            )}

            {authOpen && (
                <AuthModal
                    onClose={() => setAuthOpen(false)}
                    onAuthenticated={(user) => setCurrentUser(user)}
                />
            )}

            {selectedMovie && (
                <MovieDetailsModal
                    movie={selectedMovie}
                    // Пока открыта схема зала или окно входа, окно фильма
                    // не закрывается (в том числе по Escape).
                    onClose={() => {
                        if (!bookingSession && !authOpen) setSelectedMovie(null)
                    }}
                    getMediaUrl={getMediaUrl}
                    onBuy={(session) => setBookingSession(session)}
                />
            )}

            {/* Гость видит схему зала без возможности выбрать места. */}
            {bookingSession && (
                <BookingModal
                    session={bookingSession}
                    currentUser={currentUser}
                    onClose={() => {
                        if (!authOpen) setBookingSession(null)
                    }}
                    onRequireAuth={() => setAuthOpen(true)}
                    // После покупки и при нехватке средств ведём в личный кабинет.
                    onShowTickets={openProfile}
                    onTopUp={openProfile}
                />
            )}
        </div>
    )
}

function MovieForm({
    movieForm,
    updateMovieField,
    handleMovieSubmit,
    savingMovie,
    isEditing,
    onCancel,
}) {
    return (
        <form className="movie-admin-form" onSubmit={handleMovieSubmit}>
            <label>
                Название фильма *
                <input
                    name="title"
                    value={movieForm.title}
                    onChange={updateMovieField}
                    maxLength={200}
                    required
                />
            </label>

            <label>
                Оригинальное название
                <input
                    name="originalTitle"
                    value={movieForm.originalTitle}
                    onChange={updateMovieField}
                    maxLength={255}
                />
            </label>

            <label className="admin-wide-field">
                Описание
                <textarea
                    name="description"
                    value={movieForm.description}
                    onChange={updateMovieField}
                    rows={4}
                />
            </label>

            <label>
                Длительность (минуты) *
                <input
                    name="durationMin"
                    type="number"
                    min="1"
                    value={movieForm.durationMin}
                    onChange={updateMovieField}
                    required
                />
            </label>

            <label>
                Год выпуска
                <input
                    name="releaseYear"
                    type="number"
                    min="1888"
                    max="2100"
                    value={movieForm.releaseYear}
                    onChange={updateMovieField}
                />
            </label>

            <label>
                Страна
                <input
                    name="country"
                    value={movieForm.country}
                    onChange={updateMovieField}
                    maxLength={100}
                />
            </label>

            <label>
                Режиссёр
                <input
                    name="director"
                    value={movieForm.director}
                    onChange={updateMovieField}
                    maxLength={150}
                />
            </label>

            <label>
                Возрастной рейтинг *
                <select
                    name="ageRating"
                    value={movieForm.ageRating}
                    onChange={updateMovieField}
                    required
                >
                    <option value="0+">0+</option>
                    <option value="6+">6+</option>
                    <option value="12+">12+</option>
                    <option value="16+">16+</option>
                    <option value="18+">18+</option>
                </select>
            </label>

            <label className="admin-wide-field">
                Актёры
                <textarea
                    name="actors"
                    value={movieForm.actors}
                    onChange={updateMovieField}
                    rows={3}
                />
            </label>

            <label className="admin-wide-field">
                Постер фильма {!isEditing && '*'}
                <input
                    name="posterFile"
                    type="file"
                    accept=".jpg,.jpeg,.png,.webp,image/jpeg,image/png,image/webp"
                    onChange={updateMovieField}
                    required={!isEditing}
                />

                {isEditing && movieForm.posterUrl && (
                    <span>
                        Текущий постер сохранится, если не выбрать новый.
                    </span>
                )}
            </label>

            <label className="admin-wide-field">
                Трейлер фильма
                <input
                    name="trailerFile"
                    type="file"
                    accept=".mp4,.webm,video/mp4,video/webm"
                    onChange={updateMovieField}
                />
            </label>

            <label>
                Начало проката *
                <input
                    name="rentalStart"
                    type="date"
                    value={movieForm.rentalStart}
                    onChange={updateMovieField}
                    required
                />
            </label>

            <label>
                Конец проката *
                <input
                    name="rentalEnd"
                    type="date"
                    value={movieForm.rentalEnd}
                    onChange={updateMovieField}
                    required
                />
            </label>

            <div className="admin-form-actions admin-wide-field">
                <button
                    className="admin-primary-button"
                    type="submit"
                    disabled={savingMovie}
                >
                    {savingMovie
                        ? 'Сохранение...'
                        : isEditing
                            ? 'Сохранить изменения'
                            : 'Добавить фильм'}
                </button>

                <button
                    className="admin-secondary-button"
                    type="button"
                    onClick={onCancel}
                    disabled={savingMovie}
                >
                    Отмена
                </button>
            </div>
        </form>
    )
}

export default App