function normalize(value) {
    return (value ?? '').normalize('NFC').trim().toLocaleLowerCase('ru').replaceAll('ё', 'е')
}

export function matchesMovieSearch(movie, query) {
    const term = normalize(query)
    return [movie.title, movie.originalTitle].some(title => normalize(title).includes(term))
}
