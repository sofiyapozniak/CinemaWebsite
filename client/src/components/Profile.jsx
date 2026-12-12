
import { useCallback, useEffect, useState } from 'react'
import './Profile.css'

const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

const PROFILE_API_URL = `${API_BASE_URL}/api/Profile`
const BALANCE_API_URL = `${API_BASE_URL}/api/Balance/top-up`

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

async function getErrorMessage(response) {
    try {
        const data = await response.json()

        if (typeof data === 'string') return data
        if (data.message) return data.message

        const errorMessages = getErrorMessages(data.errors)

        if (errorMessages.length > 0) {
            return errorMessages.join(' ')
        }

        if (data.title) return data.title
    } catch {
        // Сервер мог вернуть ответ без JSON.
    }

    return `Ошибка сервера: ${response.status}`
}

function Profile({ onBack }) {
    const [profile, setProfile] = useState(null)
    const [form, setForm] = useState({
        firstName: '',
        lastName: '',
        phone: '',
    })

    const [loading, setLoading] = useState(true)
    const [saving, setSaving] = useState(false)
    const [error, setError] = useState('')
    const [message, setMessage] = useState('')

    const [topUpOpen, setTopUpOpen] = useState(false)
    const [amount, setAmount] = useState('')
    const [topUpLoading, setTopUpLoading] = useState(false)

    const token = localStorage.getItem('accessToken')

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
                throw new Error(await getErrorMessage(response))
            }

            const data = await response.json()

            setProfile(data)
            setForm({
                firstName: data.firstName ?? '',
                lastName: data.lastName ?? '',
                phone: data.phone ?? '',
            })
        } catch (err) {
            setError(err.message || 'Не удалось загрузить профиль.')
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

    function updateField(event) {
        const { name, value } = event.target

        setForm((current) => ({
            ...current,
            [name]: value,
        }))
    }

    async function handleProfileSubmit(event) {
        event.preventDefault()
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
                throw new Error(await getErrorMessage(response))
            }

            const data = await response.json()

            setProfile((current) => ({
                ...current,
                ...data,
            }))

            setMessage('Данные профиля успешно сохранены.')
        } catch (err) {
            setError(err.message || 'Не удалось сохранить изменения.')
        } finally {
            setSaving(false)
        }
    }

    async function handleTopUp(event) {
        event.preventDefault()
        setError('')
        setMessage('')

        const value = Number(amount)

        if (!Number.isFinite(value) || value < 1 || value > 5000) {
            setError('Введите сумму от 1 до 5000 BYN.')
            return
        }

        if (Number(value.toFixed(2)) !== value) {
            setError('Сумма может содержать не более двух знаков после запятой.')
            return
        }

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
                throw new Error(await getErrorMessage(response))
            }

            const data = await response.json()

            setProfile((current) => ({
                ...current,
                balance: data.balance,
            }))

            setAmount('')
            setTopUpOpen(false)
            setMessage(data.message || 'Баланс успешно пополнен.')
        } catch (err) {
            setError(err.message || 'Не удалось пополнить баланс.')
        } finally {
            setTopUpLoading(false)
        }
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

            {message && (
                <p className="profile-success" role="status">
                    {message}
                </p>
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
                            <label>
                                Сумма, BYN
                                <input
                                    type="number"
                                    min="1"
                                    max="5000"
                                    step="0.01"
                                    value={amount}
                                    onChange={(event) => setAmount(event.target.value)}
                                    placeholder="Например, 20.00"
                                    required
                                />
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
