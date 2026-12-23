import { matchesMovieSearch } from './utils/movieSearch'
import { validateMovieForm, appendMovieFiles, imageAccept, imageHint, videoAccept, videoHint } from './utils/movieForm'
import { getClientErrorMessage } from './utils/apiErrors'
import { getApiFieldErrors } from './utils/apiErrors'
import { readPurchaseReturn, savePurchaseReturn, clearPurchaseReturn } from './utils/purchaseReturn'
import AdminStatistics from './components/AdminStatistics'
import './components/FeaturePanels.css'
import { MediaPreview } from './components/MovieDocuments'
import MovieDocuments from './components/MovieDocuments'
import { useEffect, useRef, useState } from 'react'
import AuthModal from './AuthModal'
import AdminUsers from './components/AdminUsers'
import Profile from './components/Profile'
import './App.css'
import AdminSessions from './components/AdminSessions'
import MoviePage from './components/MoviePage'
import BookingModal from './components/BookingModal'
import TicketVerificationPage from './components/TicketVerificationPage'
import { UNAUTHORIZED_EVENT, getApiErrorMessage } from './api'
import auditorium from './assets/cinema-auditorium.jpg'
import lobby from './assets/cinema-lobby.jpg'
import screen from './assets/cinema-screen.jpg'
import cinemaBar from './assets/cinema-bar.jpg'
import cinemaRows from './assets/cinema-rows.jpg'

const API_BASE_URL = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '')
const MOVIES_API_URL = `${API_BASE_URL}/api/Movies`
const AUTH_API_URL = `${API_BASE_URL}/api/Auth`

const banners = [
    {
        title: 'Вечер на большом экране.',
        description:
            'От первого кадра до титров. Найдите фильм на сегодня или запланируйте следующий поход в кино.',
        image: auditorium,
    },
    {
        title: 'Время для премьеры',
        description:
            'Знакомьтесь с новинками, смотрите трейлеры и выбирайте удобный сеанс.',
        image: screen,
    },
    {
        title: 'Ваш вечер. Ваше кино.',
        description:
            'Соберите друзей, найдите подходящие места в зале и оформите билеты онлайн.',
        image: lobby,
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
    youtubeUrl: '',
    trailerUrl: '',
    posterFile: null,
    trailerFile: null,
    stillFile: null,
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
        youtubeUrl: movie.youtubeTrailerId ? 'https://youtu.be/' + movie.youtubeTrailerId : '',
        trailerUrl: movie.trailerUrl ?? '',
        posterFile: null,
        trailerFile: null,
        rentalStart: movie.rentalStart?.slice(0, 10) ?? '',
        rentalEnd: movie.rentalEnd?.slice(0, 10) ?? '',
    }
}

function routeMovie() {
    const match = window.location.pathname.match(/^\/movies\/(\d+)(\/sessions)?\/?$/)
    return match ? { id: Number(match[1]), sessionsView: Boolean(match[2]) } : window.location.pathname.startsWith('/movies/') ? { id: 0 } : null
}

function App() {
    const [movies, setMovies] = useState([])
    // Фильм, открытый на отдельной странице (клик по афише).
    const [selectedMovie, setSelectedMovie] = useState(routeMovie)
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
    const [movieFieldErrors, setMovieFieldErrors] = useState({})
    const sendingMovie = useRef(false)
    const [adminError, setAdminError] = useState('')
    const [adminMessage, setAdminMessage] = useState('')
    const [adminMovieQuery, setAdminMovieQuery] = useState('')

    const [pendingTarget, setPendingTarget] = useState(null)
    const [unsavedDialogOpen, setUnsavedDialogOpen] = useState(false)

    // Сеанс, для которого открыта покупка билетов
    const [bookingSession, setBookingSession] = useState(null)
    const [purchaseReturn, setPurchaseReturn] = useState(null)

    function navigateMovie(movie) {
        const path = movie ? '/movies/' + movie.id + (movie.sessionsView ? '/sessions' : '') : '/'
        if (window.location.pathname !== path) window.history.pushState({}, '', path)
        setSelectedMovie(movie)
    }
    useEffect(() => {
        const pop = () => { setSelectedMovie(routeMovie()); setAdminOpen(false); setProfileOpen(false) }
        window.addEventListener('popstate', pop)
        return () => window.removeEventListener('popstate', pop)
    }, [])

    const isAdmin = currentUser?.role === 'admin'
    const editingMovie = formTarget?.type === 'edit' ? formTarget.movie : null
    const showCreateForm = formTarget?.type === 'create'
    const adminMovies = movies.filter(movie => movie.id === editingMovie?.id || matchesMovieSearch(movie, adminMovieQuery))

    const isDirty =
        formTarget !== null &&
        JSON.stringify({
            ...movieForm,
            posterFile: movieForm.posterFile?.name ?? '',
            trailerFile: movieForm.trailerFile?.name ?? '',
            stillFile: movieForm.stillFile?.name ?? '',
        }) !==
        JSON.stringify({
            ...initialMovieForm,
            posterFile: initialMovieForm.posterFile?.name ?? '',
            trailerFile: initialMovieForm.trailerFile?.name ?? '',
            stillFile: initialMovieForm.stillFile?.name ?? '',
        })

    async function loadMovies({ background = false } = {}) {
        try {
            if (!background) {
                setLoading(true)
                setError('')
            }

            const response = await fetch(MOVIES_API_URL)

            if (!response.ok) {
                throw new Error(`Ошибка сервера: ${response.status}`)
            }

            const data = await response.json()
            setMovies(data)
            return true
        } catch (err) {
            console.error('Ошибка загрузки фильмов:', err)
            if (!background) setError(
                'Не удалось загрузить каталог. Проверьте подключение и повторите попытку.',
            )
            return false
        } finally {
            if (!background) setLoading(false)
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
                    'Не удалось загрузить каталог. Проверьте подключение и повторите попытку.',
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
                    const pending = readPurchaseReturn(sessionStorage, user.userId)
                    if (pending) {
                        setPurchaseReturn(pending)
                        if (pending.phase === 'resume') setBookingSession({ id: pending.sessionId, returnHoldId: pending.holdId })
                        else setProfileOpen(true)
                    }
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
            setBookingSession(null)
            setPurchaseReturn(null)
            clearPurchaseReturn(sessionStorage)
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

        const matchesSearch = matchesMovieSearch(movie, search)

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

    function openTarget(target, keepMessage = false) {
        setMovieFieldErrors({})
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
        if (!keepMessage) setAdminMessage('')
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
        setMovieFieldErrors({})
        setAdminError('')
        setAdminMessage('')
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

        const isEditing = formTarget.type === 'edit'
        const fields = validateMovieForm(movieForm, isEditing)
        setMovieFieldErrors(fields)
        if (Object.keys(fields).length) {
            setAdminError('Проверьте выделенные поля формы.')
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

        if (movieForm.youtubeUrl.trim()) formData.append('youtubeUrl', movieForm.youtubeUrl.trim())
        else if (isEditing && initialMovieForm.youtubeUrl) formData.append('removeYoutubeTrailer', 'true')
        appendMovieFiles(formData, movieForm)

        if (sendingMovie.current) return false
        sendingMovie.current = true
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
            setMovieFieldErrors(getApiFieldErrors(responseData))

            if (!response.ok) {
                if (response.status === 401 || response.status === 403) {
                    throw new Error(
                        'Нет доступа. Проверьте, что вы вошли именно как администратор.',
                    )
                }

                throw new Error(getApiErrorMessage(responseData, response.status))
            }

            if (!isEditing && movieForm.stillFile) {
                try {
                    const body = new FormData()
                    body.append('documentType', 'still')
                    body.append('file', movieForm.stillFile)
                    const upload = await fetch(API_BASE_URL + '/api/documents/movie/' + responseData.id, {
                        method: 'POST', headers: { Authorization: 'Bearer ' + token }, body,
                    })
                    if (!upload.ok) throw new Error(getApiErrorMessage(await upload.json().catch(() => null), upload.status))
                } catch (error) {
                    await loadMovies()
                    openTarget({ type: 'edit', movie: responseData })
                    setAdminError('Фильм сохранён. Кадр не загружен. Выберите его повторно. ' + getClientErrorMessage(error, ''))
                    return false
                }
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
                getClientErrorMessage(err, 'Произошла ошибка при сохранении фильма.'),
            )
            return false
        } finally {
            sendingMovie.current = false
            setSavingMovie(false)
        }
    }

    async function handleMovieSubmit(event) {
        event.preventDefault()

        const saved = await saveCurrentMovie()

        if (saved) {
            openTarget(null, true)
        }
    }

    async function deleteMovie(movie) {
        if (sendingMovie.current || formTarget) return
        if (!window.confirm(`Удалить фильм «${movie.title}»? Фильмы со связанными данными удалить нельзя.`)) return

        sendingMovie.current = true
        setSavingMovie(true)
        setAdminError('')
        setAdminMessage('')
        try {
            const response = await fetch(`${MOVIES_API_URL}/${movie.id}`, {
                method: 'DELETE',
                headers: { Authorization: `Bearer ${localStorage.getItem('accessToken') || ''}` },
            })
            if (!response.ok) throw new Error(getApiErrorMessage(await response.json().catch(() => null), response.status))
            const refreshed = await loadMovies()
            setAdminMessage(refreshed ? 'Фильм удалён.' : 'Фильм удалён. Обновите список.')
        } catch (error) {
            setAdminError(getClientErrorMessage(error, 'Не удалось удалить фильм.'))
        } finally {
            sendingMovie.current = false
            setSavingMovie(false)
        }
    }


    function discardAndContinue() {
        applyPendingAction(pendingTarget)
    }

    function cancelUnsavedDialog() {
        setPendingTarget(null)
        setUnsavedDialogOpen(false)
    }

   function logout() {
    clearPurchaseReturn(sessionStorage)
    setPurchaseReturn(null)
    setBookingSession(null)
    localStorage.removeItem('accessToken')
    setCurrentUser(null)
    setAdminOpen(false)
    setProfileOpen(false)
    openTarget(null)
}

    // Ведёт в личный кабинет из схемы зала, закрывая её и окно фильма.
    function openProfile() {
        setBookingSession(null)
        navigateMovie(null)
        setProfileOpen(true)
    }

    function openTopUp(holdId) {
        if (!currentUser || !bookingSession || !holdId) return
        setPurchaseReturn(savePurchaseReturn(sessionStorage, currentUser.userId, bookingSession.id, holdId))
        openProfile()
    }

    function resumePurchase() {
        if (!purchaseReturn || purchaseReturn.userId !== currentUser?.userId) return
        const context = savePurchaseReturn(sessionStorage, currentUser.userId, purchaseReturn.sessionId, purchaseReturn.holdId, 'resume')
        setPurchaseReturn(context)
        setProfileOpen(false)
        setBookingSession({ id: context.sessionId, returnHoldId: context.holdId })
    }

    function finishPurchaseReturn() {
        clearPurchaseReturn(sessionStorage)
        setPurchaseReturn(null)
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

    function showHome(section) {
        setAdminOpen(false)
        setProfileOpen(false)
        setBookingSession(null)
        openTarget(null)
        navigateMovie(null)
        window.history.replaceState({}, '', section ? '/#' + section : '/')
        requestAnimationFrame(() => section ? document.getElementById(section)?.scrollIntoView() : window.scrollTo(0, 0))
    }

    function homeLink(event, section) {
        event.preventDefault()
        if (savingMovie) return
        if (adminOpen && formTarget && isDirty) {
            setPendingTarget({ type: 'home', section })
            setUnsavedDialogOpen(true)
        } else showHome(section)
    }

    function applyPendingAction(target) {
        if (target?.type === 'home') { showHome(target.section); return }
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
            showHome('afisha')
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
                    href="/" aria-label="CinemaWebsite — главная" onClick={event => homeLink(event, '')}>
                    <span className="brand-mark" aria-hidden="true">▶</span>Cinema<span className="brand-period">.</span>
                </a>
                <nav className="navigation" aria-label="Основное меню">
                    <a href="/#afisha" onClick={event => homeLink(event, 'afisha')}>Афиша</a>
                    <a href="/#about" onClick={event => homeLink(event, 'about')}>О проекте</a>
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

                            showHome('afisha')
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
                    <button type="button" onClick={() => { setSearchOpen(false); setSearch('') }}>
                        Закрыть
                    </button>
                </div>
            )}


            {/* Страница фильма сохраняется под окном выбора мест или входа. */}
            {selectedMovie && !adminOpen && !(profileOpen && currentUser) ? (
                <MoviePage
                    movie={selectedMovie}
                    key={selectedMovie.id + (selectedMovie.sessionsView ? '-sessions' : '')}
                    currentUser={currentUser}
                    onRequireAuth={() => setAuthOpen(true)}
                    onSessions={() => navigateMovie({ ...selectedMovie, sessionsView: true })}
                    getMediaUrl={getMediaUrl}
                    onClose={() => {
                        if (!bookingSession && !authOpen) navigateMovie(selectedMovie.sessionsView ? { ...selectedMovie, sessionsView: false } : null)
                    }}
                    onBuy={(session) => setBookingSession(session)}
                />
            ) : adminOpen && isAdmin ? (
                <main className="admin-page">                    <div className="admin-heading">
                        <div>
                            <span className="eyebrow">CinemaWebsite</span>
                            <h1>
                                {adminSection === 'movies'
                                    ? 'Управление фильмами'
                                    : adminSection === 'sessions'
                                        ? 'Управление сеансами'
                                        : adminSection === 'statistics' ? 'Статистика кинотеатра' : 'Управление пользователями'}
                            </h1>
                            {adminSection !== 'movies' && <p>
                                {adminSection === 'sessions'
                                        ? 'Создавайте расписание, изменяйте и отменяйте сеансы.'
                                        : adminSection === 'statistics' ? 'Продажи, отзывы и оценки зрителей.' : 'Просматривайте пользователей и управляйте доступом к аккаунтам.'}
                            </p>}
                        </div>

                        {adminSection === 'movies' && !showCreateForm && (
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
                        <button type="button" className={adminSection === 'statistics' ? 'active' : ''} onClick={() => setAdminSection('statistics')} disabled={formTarget !== null}>Статистика</button>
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
                                        fieldErrors={movieFieldErrors}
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
                                    <input type="search" aria-label="Поиск фильма по названию" placeholder="Поиск по названию"
                                        value={adminMovieQuery} onChange={event => setAdminMovieQuery(event.target.value)} />
                                </div>

                                {loading ? (
                                    <p className="empty-message">Загружаем фильмы...</p>
                                ) : error ? (
                                    <p className="admin-error">{error}</p>
                                ) : movies.length === 0 ? (
                                    <p className="empty-message">Фильмов пока нет.</p>
                                ) : adminMovies.length === 0 ? (
                                    <p className="empty-message">По этому запросу ничего не найдено.</p>
                                ) : (
                                    <div className="admin-movie-list">
                                        {adminMovies.map((movie) => {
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

                                                        {!isThisMovieEditing && <div className="admin-movie-actions">
                                                        <button
                                                            className="admin-edit-button"
                                                            type="button"
                                                            onClick={() => openEditMovie(movie)}
                                                            disabled={savingMovie}
                                                        >
                                                            Редактировать
                                                        </button>
                                                        <button className="admin-danger-button" type="button" disabled={savingMovie || !!formTarget}
                                                            aria-label={`Удалить фильм «${movie.title}»`} onClick={() => deleteMovie(movie)}>Удалить</button>
                                                        </div>}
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
                                                                fieldErrors={movieFieldErrors}
                                                                updateMovieField={updateMovieField}
                                                                handleMovieSubmit={handleMovieSubmit}
                                                                savingMovie={savingMovie}
                                                                movieId={movie.id}
                                                                onMediaChanged={() => loadMovies({ background: true })}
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
                        adminSection === 'statistics' ? <AdminStatistics /> : <AdminUsers />
                    )}
                </main>
            ) : profileOpen && currentUser ? (

                <Profile onBack={() => setProfileOpen(false)}
                    startTopUp={purchaseReturn?.userId === currentUser.userId && purchaseReturn.phase === 'topup'}
                    onTopUpSuccess={resumePurchase}
                    onResumePurchase={purchaseReturn?.userId === currentUser.userId ? resumePurchase : undefined} />
            ) : (
                <main>
                    <section className="hero">
                        <div
                            className="hero-background"
                            aria-hidden="true"
                            key={currentBanner.image}
                            style={{ '--hero-image': `url("${currentBanner.image}")` }}
                        />

                        <div className="hero-content">
                            <h1>{currentBanner.title}</h1>
                            <p>{currentBanner.description}</p>
                            <a href="#afisha" className="hero-button">
                                Смотреть афишу <span>→</span>
                            </a>
                        </div>

                        <div className="banner-controls" role="group" aria-label="Баннеры">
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
                                        aria-current={index === bannerIndex ? 'true' : undefined}
                                    />
                                ))}
                            </div>
                        </div>
                    </section>

                    <section className="movies-section" id="afisha">
                        <div className="section-heading">
                            <h2>Афиша</h2>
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
                                <div className="empty-message" role="alert">{error} <button type="button" className="admin-secondary-button" onClick={loadMovies}>Повторить</button></div>
                            ) : visibleMovies.length > 0 ? (
                                visibleMovies.map((movie) => (
                                    <article
                                        className="movie-card"
                                        key={movie.id}
                                        role="button"
                                        tabIndex={0}
                                        onClick={() => navigateMovie(movie)}
                                        onKeyDown={(event) => {
                                            if (event.key === 'Enter' || event.key === ' ') {
                                                event.preventDefault()
                                                navigateMovie(movie)
                                            }
                                        }}
                                        aria-label={`Подробнее о фильме ${movie.title}`}
                                    >
                                        <div className="movie-poster">
                                            {movie.posterUrl && (
                                                <img
                                                    className="poster-image"
                                                    src={getMediaUrl(movie.posterUrl)}
                                                        alt=""
                                                        loading="lazy"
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
                                            <div className="movie-meta">
                                                <span>
                                                    ◷ {formatDuration(movie.durationMin)}
                                                </span>
                                                <span>{movie.releaseYear}</span>
                                            </div>
                                            <span className="movie-card-arrow" aria-hidden="true">↗</span>
                                        </div>
                                    </article>
                                ))
                            ) : (
                                <p className="empty-message">Фильмы не найдены.</p>
                            )}
                        </div>
                    </section>

                    <section className="about-section" id="about">
                        <div className="about-visual" aria-hidden="true">
                            <img src={cinemaRows} alt="" loading="lazy" />
                            <img src={cinemaBar} alt="" loading="lazy" />
                        </div>
                        <div className="about-copy">
                            <h2>Спланируйте свой киновечер</h2>
                            <p>Откройте фильм в афише, чтобы посмотреть трейлер и расписание. Выберите время и места на схеме зала. Купленные билеты будут доступны в личном кабинете.</p>
                            <a className="all-link" href="#afisha">Выбрать фильм <span aria-hidden="true">↗</span></a>
                        </div>
                    </section>
                </main>
            )}

            <footer className="footer">
                <a className="logo" href="/" onClick={event => homeLink(event, '')}>
                    <span className="brand-mark" aria-hidden="true">▶</span>Cinema<span className="brand-period">.</span>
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
                    onTopUp={openTopUp}
                    onPurchased={finishPurchaseReturn}
                    onHoldChanged={holdId => {
                        if (!holdId) { finishPurchaseReturn(); return }
                        if (currentUser?.userId) setPurchaseReturn(savePurchaseReturn(sessionStorage, currentUser.userId, bookingSession.id, holdId, 'resume'))
                    }}
                />
            )}
        </div>
    )
}

export function MovieForm({
    movieId, onMediaChanged,
    fieldErrors,
    movieForm,
    updateMovieField,
    handleMovieSubmit,
    savingMovie,
    isEditing,
    onCancel,
}) {
    return (
        <form className="movie-admin-form" onSubmit={handleMovieSubmit} noValidate>
            <fieldset className="admin-wide-field movie-form-group">
                <legend>Сведения о фильме</legend>
            <label>
                Название фильма *
                <input
                    name="title"
                    value={movieForm.title}
                    onChange={updateMovieField}
                    maxLength={200}
                    required
                />
            {fieldErrors.title && <span className="profile-error" role="alert">{fieldErrors.title}</span>}
            </label>

            <label>
                Оригинальное название
                <input
                    name="originalTitle"
                    value={movieForm.originalTitle}
                    onChange={updateMovieField}
                    maxLength={255}
                />
            {fieldErrors.originaltitle && <span className="profile-error" role="alert">{fieldErrors.originaltitle}</span>}
            </label>

            <label className="admin-wide-field">
                Описание
                <textarea
                    name="description"
                    value={movieForm.description}
                    onChange={updateMovieField}
                    rows={4}
                />
            {fieldErrors.description && <span className="profile-error" role="alert">{fieldErrors.description}</span>}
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
            {fieldErrors.durationmin && <span className="profile-error" role="alert">{fieldErrors.durationmin}</span>}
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
            {fieldErrors.releaseyear && <span className="profile-error" role="alert">{fieldErrors.releaseyear}</span>}
            </label>

            <label>
                Страна
                <input
                    name="country"
                    value={movieForm.country}
                    onChange={updateMovieField}
                    maxLength={100}
                />
            {fieldErrors.country && <span className="profile-error" role="alert">{fieldErrors.country}</span>}
            </label>

            <label>
                Режиссёр
                <input
                    name="director"
                    value={movieForm.director}
                    onChange={updateMovieField}
                    maxLength={150}
                />
            {fieldErrors.director && <span className="profile-error" role="alert">{fieldErrors.director}</span>}
            </label>

            <label>
                Возрастной рейтинг *
                <select
                    name="ageRating"
                    value={movieForm.ageRating}
                    onChange={updateMovieField}
                    required
                >
                    {movieForm.ageRating && !['0+', '6+', '12+', '16+', '18+'].includes(movieForm.ageRating) &&
                        <option value={movieForm.ageRating}>{movieForm.ageRating}</option>}
                    <option value="0+">0+</option>
                    <option value="6+">6+</option>
                    <option value="12+">12+</option>
                    <option value="16+">16+</option>
                    <option value="18+">18+</option>
                </select>
            {fieldErrors.agerating && <span className="profile-error" role="alert">{fieldErrors.agerating}</span>}
            </label>

            <label className="admin-wide-field">
                Актёры
                <textarea
                    name="actors"
                    value={movieForm.actors}
                    onChange={updateMovieField}
                    rows={3}
                />
            {fieldErrors.actors && <span className="profile-error" role="alert">{fieldErrors.actors}</span>}
            </label>

            </fieldset>
            <fieldset className="admin-wide-field movie-form-group">
                <legend>Прокат</legend>
            <label>
                Начало проката *
                <input
                    name="rentalStart"
                    type="date"
                    value={movieForm.rentalStart}
                    onChange={updateMovieField}
                    required
                />
            {fieldErrors.rentalstart && <span className="profile-error" role="alert">{fieldErrors.rentalstart}</span>}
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
            {fieldErrors.rentalend && <span className="profile-error" role="alert">{fieldErrors.rentalend}</span>}
            </label>
            </fieldset>

            <fieldset className="film-media admin-wide-field">
                <legend>Медиафайлы фильма</legend>
                <label>Ссылка на трейлер YouTube
                    <input type="url" name="youtubeUrl" value={movieForm.youtubeUrl} onChange={updateMovieField} placeholder="https://youtu.be/…" />
                    {fieldErrors.youtubeurl && <span className="profile-error" role="alert">{fieldErrors.youtubeurl}</span>}
                </label>
                <MovieDocuments key={movieId || 'new'} movieId={movieId} editable onChanged={onMediaChanged}
                    renderMedia={documents => {
                        const primary = type => documents.find(doc => doc.documentType === type && doc.isPrimary)
                        const mediaUrl = type => {
                            const url = movieForm[type + 'Url']
                            return getMediaUrl(primary(type)?.url || (url?.startsWith('/api/documents/') && movieId ? '' : url))
                        }
                        const mediaName = type => primary(type)?.originalFileName || movieForm[type + 'Url']?.split('/').pop()
                        return <>
            <label className="admin-wide-field">
                {isEditing ? 'Заменить постер' : 'Постер фильма *'}
                <input
                    name="posterFile"
                    type="file"
                    accept={imageAccept}
                    onChange={updateMovieField}
                    required={!isEditing}
                />

                <MediaPreview kind="poster" file={movieForm.posterFile} url={mediaUrl('poster')} name={mediaName('poster')} />
                <small className="admin-media-hint">{imageHint} · лучше вертикальный постер 2:3</small>
            {fieldErrors.poster && <span className="profile-error" role="alert">{fieldErrors.poster}</span>}
            </label>

            <label className="admin-wide-field">
                Видео трейлера
                <input
                    name="trailerFile"
                    type="file"
                    accept={videoAccept}
                    onChange={updateMovieField}
                />
                <MediaPreview kind="trailer" file={movieForm.trailerFile} url={mediaUrl('trailer')} name={mediaName('trailer')} />
                <small className="admin-media-hint">{videoHint}</small>
            {fieldErrors.trailer && <span className="profile-error" role="alert">{fieldErrors.trailer}</span>}
            </label>

                        </>
                    }}
                />
                {!movieId && <label>Первый кадр для галереи<input type="file" name="stillFile" accept={imageAccept} onChange={updateMovieField} />
                    <small className="admin-media-hint">{imageHint} · лучше горизонтальный кадр 16:9</small>
                    {fieldErrors.still && <span className="profile-error" role="alert">{fieldErrors.still}</span>}
                    <MediaPreview kind="still" file={movieForm.stillFile} />
                </label>}
            </fieldset>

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
