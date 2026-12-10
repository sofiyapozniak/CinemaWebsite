
import { useCallback, useEffect, useState } from 'react'

const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

function AdminUsers() {
    const [users, setUsers] = useState([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [message, setMessage] = useState('')
    const [processingId, setProcessingId] = useState(null)

    const loadUsers = useCallback(async (showLoading = true) => {
        if (showLoading) {
            setLoading(true)
            setError('')
        }

        const token = localStorage.getItem('accessToken')

        if (!token) {
            setError('Необходимо войти в аккаунт администратора.')
            setLoading(false)
            return
        }

        try {
            const response = await fetch(`${API_BASE_URL}/api/AdminUsers`, {
                headers: {
                    Authorization: `Bearer ${token}`,
                },
            })

            const data = await response.json().catch(() => null)

            if (!response.ok) {
                throw new Error(
                    data?.message || data?.title ||
                    'Не удалось загрузить пользователей.',
                )
            }

            setUsers(data)
        } catch (err) {
            setError(err.message || 'Ошибка загрузки пользователей.')
        } finally {
            setLoading(false)
        }
    }, [])

    useEffect(() => {
        let active = true

        Promise.resolve().then(() => {
            if (active) {
                loadUsers(false)
            }
        })

        return () => {
            active = false
        }
    }, [loadUsers])

    async function toggleBlock(user) {
        const token = localStorage.getItem('accessToken')
        const action = user.isBlocked ? 'unblock' : 'block'

        setProcessingId(user.id)
        setError('')
        setMessage('')

        try {
            const response = await fetch(
                `${API_BASE_URL}/api/AdminUsers/${user.id}/${action}`,
                {
                    method: 'PUT',
                    headers: {
                        Authorization: `Bearer ${token}`,
                    },
                },
            )

            const data = await response.json().catch(() => null)

            if (!response.ok) {
                throw new Error(
                    data?.message || data?.title ||
                    'Не удалось изменить статус пользователя.',
                )
            }

            setMessage(
                user.isBlocked
                    ? 'Аккаунт пользователя разблокирован.'
                    : 'Аккаунт пользователя заблокирован.',
            )

            await loadUsers()
        } catch (err) {
            setError(err.message || 'Произошла ошибка.')
        } finally {
            setProcessingId(null)
        }
    }

    if (loading) {
        return <p className="empty-message">Загружаем пользователей...</p>
    }

    return (
        <section className="admin-users-section">
            <div className="admin-list-heading">
                <h2>Пользователи</h2>
                <span>{users.length} чел.</span>
            </div>

            {message && (
                <p className="admin-success" role="status">
                    {message}
                </p>
            )}

            {error && (
                <p className="admin-error" role="alert">
                    {error}
                </p>
            )}

            <button
                className="admin-secondary-button"
                type="button"
                onClick={loadUsers}
                disabled={processingId !== null}
            >
                Обновить список
            </button>

            {users.length === 0 ? (
                <p className="empty-message">Пользователей пока нет.</p>
            ) : (
                <div className="admin-users-list">
                    {users.map((user) => (
                        <article className="admin-user-item" key={user.id}>
                            <div className="admin-user-info">
                                <h3>
                                    {user.firstName} {user.lastName}
                                </h3>
                                <p>{user.email}</p>
                                <p>
                                    Телефон: {user.phone || 'Не указан'}
                                </p>
                                <p>
                                    Баланс: {Number(user.balance).toFixed(2)} BYN
                                </p>
                                <span
                                    className={
                                        user.isBlocked
                                            ? 'admin-user-status blocked'
                                            : 'admin-user-status active'
                                    }
                                >
                                    {user.isBlocked ? 'Заблокирован' : 'Активен'}
                                </span>
                            </div>

                            <button
                                className={
                                    user.isBlocked
                                        ? 'admin-secondary-button'
                                        : 'admin-danger-button'
                                }
                                type="button"
                                onClick={() => toggleBlock(user)}
                                disabled={processingId !== null}
                            >
                                {processingId === user.id
                                    ? 'Подождите...'
                                    : user.isBlocked
                                        ? 'Разблокировать'
                                        : 'Заблокировать'}
                            </button>
                        </article>
                    ))}
                </div>
            )}
        </section>
    )
}

export default AdminUsers
