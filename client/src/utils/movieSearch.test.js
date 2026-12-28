import test from 'node:test'
import assert from 'node:assert/strict'
import { matchesMovieSearch } from './movieSearch.js'

test('поиск по двум названиям допускает пробелы, другой регистр и пустой запрос', () => {
    const film = { title: 'Дюна', originalTitle: 'Dune' }
    for (const query of ['  ДЮН ', ' une ', '  ']) assert.ok(matchesMovieSearch(film, query))
    assert.equal(matchesMovieSearch({ title: 'Кино' }, 'дюна'), false)
})

test('русские е и ё эквивалентны при поиске', () => {
    const movie = { title: 'Увидеть всё', originalTitle: 'You Can See Everything' }
    for (const q of [' УВИДЕТЬ ВСЕ ', 'всё', 'you can SEE']) assert.ok(matchesMovieSearch(movie, q))
    assert.equal(matchesMovieSearch(movie, 'невидимый'), false)
})
