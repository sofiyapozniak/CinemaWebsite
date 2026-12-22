import { getClientErrorMessage } from '../utils/apiErrors'
import { getApiErrorMessage } from '../api'

import { useCallback, useEffect, useRef, useState } from 'react'

const API_BASE_URL = (
    import.meta.env.VITE_API_URL || 'http://localhost:8080'
).replace(/\/+$/, '')

function AdminUsers() {
    const [users, setUsers] = useState([])
    const [loading, setLoading] = useState(true)
    const [error, setError] = useState('')
    const [message, setMessage] = useState('')
    const [processingId, setProcessingId] = useState(null)
    const [search, setSearch] = useState('')
    const [page, setPage] = useState(1)
    const [total, setTotal] = useState(0)
    const version = useRef(0)
    const changing = useRef(false)

    const loadUsers = useCallback(async (showLoading = true) => {
        const id = ++version.current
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
            const response = await fetch(`${API_BASE_URL}/api/AdminUsers/search?${new URLSearchParams({ search, page })}`, {
                headers: {
                    Authorization: `Bearer ${token}`,
                },
            })

            const data = await response.json().catch(() => null)

            if (!response.ok) {
                throw new Error(
                    getApiErrorMessage(data, response.status) ||
                    'Не удалось загрузить пользователей.',
                )
            }

            if (id !== version.current) return
            setError('')
            setUsers(data.items)
            setTotal(data.total)
        } catch (err) {
            if (id === version.current) setError(getClientErrorMessage(err, 'Ошибка загрузки пользователей.'))
        } finally {
            if (id === version.current) setLoading(false)
        }
    }, [page, search])

    useEffect(() => {
        let active = true

        const timer = setTimeout(() => {
            if (active) {
                loadUsers(true)
            }
        }, 300)

        return () => {
            active = false
            clearTimeout(timer)
            version.current += 1
        }
    }, [loadUsers])

    async function toggleBlock(user) {
        if (changing.current) return
        changing.current = true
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
            setError(getClientErrorMessage(err, 'Произошла ошибка.'))
        } finally {
            changing.current = false
            setProcessingId(null)
        }
    }

    const filteredUsers = users

    return (
        <section className="admin-users-section">
            <div className="admin-list-heading">
                <h2>Пользователи</h2>
                <span>{users.length} из {total} чел.</span>
            </div>

            <input
                className="admin-search"
                type="search"
                value={search}
                onChange={(event) => { setSearch(event.target.value); setPage(1) }}
                maxLength={150}
                placeholder="Поиск по имени, фамилии или email"
                aria-label="Поиск пользователей"
            />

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
                onClick={() => loadUsers()}
                disabled={processingId !== null}
            >
                Обновить список
            </button>

            {loading && <p role="status">Загружаем пользователей…</p>}
            {users.length === 0 ? (
                <p className="empty-message">Пользователи не найдены.</p>
            ) : filteredUsers.length === 0 ? (
                <p className="empty-message">Никто не подходит под запрос «{search}».</p>
            ) : (
                <div className="admin-users-list">
                    {filteredUsers.map((user) => (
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
            <nav className="admin-pagination" aria-label="Страницы пользователей"><button disabled={page === 1 || loading} onClick={() => setPage(page - 1)}>Назад</button><span>{page} / {Math.max(1, Math.ceil(total / 20))}</span><button disabled={page * 20 >= total || loading} onClick={() => setPage(page + 1)}>Далее</button></nav>
        </section>
    )
}

export default AdminUsers
