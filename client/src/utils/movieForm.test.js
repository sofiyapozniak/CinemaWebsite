import test from 'node:test'
import assert from 'node:assert/strict'
import { validateMovieForm, appendMovieFiles } from './movieForm.js'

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
