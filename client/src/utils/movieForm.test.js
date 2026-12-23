import test from 'node:test'
import assert from 'node:assert/strict'
import { validateMovieForm, appendMovieFiles, validateMediaFile } from './movieForm.js'

const movie = { title: 'Фильм', durationMin: 120, rentalStart: '2026-12-01', rentalEnd: '2026-12-30', posterUrl: '/api/documents/1/content' }
test('редактирование без нового постера сохраняет прежний контракт файлов', () => {
    assert.deepEqual(validateMovieForm(movie, true), {})
    const body = new FormData()
    appendMovieFiles(body, movie)
    assert.equal(body.has('poster'), false)
    assert.equal(body.has('trailer'), false)
    assert.equal(movie.posterUrl, '/api/documents/1/content')
})
test('новый файл отправляется только при явном выборе', () => {
    const file = new File(['image'], 'new.png', { type: 'image/png' })
    const body = new FormData()
    appendMovieFiles(body, { ...movie, posterFile: file })
    assert.equal(body.get('poster'), file)
})
test('неправильные даты редактирования дают ошибку даты, а не постера', () => {
    const errors = validateMovieForm({ ...movie, rentalEnd: '2026-11-30' }, true)
    assert.deepEqual(Object.keys(errors), ['rentalend'])
    assert.match(errors.rentalend, /раньше даты начала проката/)
    assert.ok(validateMovieForm(movie, false).poster)
})

test('ограничения медиа учитывают назначение, формат и размер', () => {
    const image = { name: 'frame.WEBP', type: 'image/webp', size: 10 * 1024 * 1024 }
    assert.equal(validateMediaFile(image, 'poster'), '')
    assert.match(validateMediaFile({ ...image, size: image.size + 1 }, 'still'), /10 МБ/)
    assert.match(validateMediaFile({ ...image, size: 0 }, 'still'), /пуст/)
    assert.match(validateMediaFile({ ...image, name: 'frame.jpg' }, 'still'), /JPG/)
    assert.match(validateMediaFile(image, 'trailer'), /MP4/)
    assert.match(validateMediaFile({ name: 'film.mp4', type: 'video/mp4', size: 500 * 1024 * 1024 + 1 }, 'trailer'), /500 МБ/)
})
