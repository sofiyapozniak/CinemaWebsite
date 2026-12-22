import { getClientErrorMessage } from '../utils/apiErrors'
import { getApiErrorMessage } from '../api'
import { useEffect, useRef, useState } from 'react'

const api = (import.meta.env.VITE_API_URL || 'http://localhost:8080').replace(/\/+$/, '')

export function MediaPreview({ kind, file, url, name }) {
    const ref = useRef(null)
    useEffect(() => {
        if (!file || !ref.current) return
        const local = URL.createObjectURL(file)
        ref.current.src = local
        return () => URL.revokeObjectURL(local)
    }, [file, url])
    if (!file && !url) return null
    return <span className="media-preview">
        {kind === 'trailer' ? <video key={file ? 'file' : url} ref={ref} controls playsInline preload="metadata" src={file ? undefined : url} /> :
            <img key={file ? 'file' : url} ref={ref} src={file ? undefined : url} alt={file?.name || name || 'Предпросмотр'} />}
        <small>{file?.name || name}</small>
    </span>
}

export default function MovieDocuments({ movieId, editable = false, onChanged, legacyTrailer, renderMedia }) {
    const [documents, setDocuments] = useState([])
    const [error, setError] = useState('')
    const [busy, setBusy] = useState(false)
    const [selectedFile, setSelectedFile] = useState(null)
    const [expanded, setExpanded] = useState(null)
    const dialog = useRef(null)
    useEffect(() => { if (expanded) dialog.current?.showModal() }, [expanded])
    const changing = useRef(false)

    useEffect(() => {
        if (!movieId) return
        const controller = new AbortController()
        fetch(`${api}/api/documents/movie/${movieId}`, { signal: controller.signal, cache: 'no-store' })
            .then(async response => {
                if (!response.ok) throw new Error('Не удалось загрузить файлы фильма.')
                setDocuments(await response.json())
            })
            .catch(error => { if (error.name !== 'AbortError') setError(getClientErrorMessage(error, 'Не удалось обработать файл.')) })
        return () => controller.abort()
    }, [movieId])

    async function change(url, options) {
        if (changing.current) return
        changing.current = true
        setBusy(true)
        setError('')
        try {
            const response = await fetch(url, {
                ...options,
                headers: { Authorization: `Bearer ${localStorage.getItem('accessToken') || ''}` },
            })
            if (!response.ok) {
                const body = await response.json().catch(() => ({}))
                throw new Error(getApiErrorMessage(body, response.status))
            }
            const refreshed = await fetch(`${api}/api/documents/movie/${movieId}`, { cache: 'no-store' })
            if (!refreshed.ok) throw new Error('Изменение сохранено. Обновите список файлов.')
            setDocuments(await refreshed.json())
            await onChanged?.()
            return true
        } catch (error) {
            setError(getClientErrorMessage(error, 'Не удалось обработать файл.'))
        } finally {
            changing.current = false
            setBusy(false)
        }
    }

    async function upload() {
        const file = selectedFile
        if (!file) return
        if (file.size > 10 * 1024 * 1024) { setError('Размер кадра не должен превышать 10 МБ.'); return }
        const body = new FormData()
        body.append('file', file)
        body.append('documentType', 'still')
        if (await change(`${api}/api/documents/movie/${movieId}`, { method: 'POST', body })) setSelectedFile(null)
    }

    const visible = documents.filter(document => document.documentType === 'still')
    const trailers = documents.filter(doc => doc.documentType === 'trailer')
    const trailer = trailers.find(doc => doc.isPrimary) ?? trailers.at(-1)
    const source = trailer ? api + trailer.url : legacyTrailer
    if (!editable && !source && !visible.length && !error) return null
    return (
        <section className="movie-documents">
            {renderMedia?.(documents)}
            {!editable && source && <><h2>Трейлер</h2>
                <video key={source} className="movie-page-trailer" src={source} controls playsInline preload="metadata"
                    onError={() => setError('Не удалось воспроизвести трейлер. Проверьте подключение и формат видео.')} />
            </>}
            {(movieId && editable || visible.length > 0) ? <h3>Кадры из фильма</h3> : null}
            {error && <p role="alert" className="admin-error">{error}</p>}
            {editable && movieId && <label>Добавить кадр (до 10 МБ)
                <input type="file" accept=".jpg,.jpeg,.png,.webp" disabled={busy} onChange={event => { setSelectedFile(event.target.files[0]); event.target.value = ''; setError('') }} />
            </label>}
            {editable && selectedFile && <><MediaPreview kind="still" file={selectedFile} /><button type="button" disabled={busy} onClick={upload}>Загрузить кадр</button></>}
            <div className="movie-stills">
                {visible.map(document => <figure key={document.id}>
                    {document.documentType !== 'trailer' && <button type="button" className="still-open" onClick={() => setExpanded(document)}><img src={`${api}${document.url}`} alt={document.originalFileName} loading="lazy" onError={() => setError('Не удалось загрузить изображение фильма.')} /></button>}
                    {editable && <figcaption>{document.originalFileName}
                        <button type="button" disabled={busy} onClick={() => {
                            if (window.confirm('Удалить этот файл из хранилища?')) change(`${api}/api/documents/${document.id}`, { method: 'DELETE' })
                        }}>Удалить</button>
                    </figcaption>}
                </figure>)}
            </div>
            {editable && documents.some(d => d.documentType !== 'still') && <details>
                <summary>Загруженные постеры и трейлеры</summary>
                {documents.filter(d => d.documentType !== 'still').map(d => <p key={d.id}>{d.originalFileName} <button type="button" disabled={busy} onClick={() => {
                    if (window.confirm('Удалить ' + d.originalFileName + '?')) change(api + '/api/documents/' + d.id, { method: 'DELETE' })
                }}>Удалить</button></p>)}
            </details>}
            {expanded && <dialog className="still-dialog" ref={dialog} onClose={() => setExpanded(null)}>
                <button type="button" onClick={() => dialog.current.close()}>Закрыть</button>
                <img src={api + expanded.url} alt={expanded.originalFileName} />
            </dialog>}
        </section>
    )
}
