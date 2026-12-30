import { install, mark } from './abbreviations.js'

export default {
  start: async () => {
    const response = await fetch(new URL('abbreviations.json', import.meta.url))
    if (!response.ok) return
    const list = await response.json()
    const article = document.querySelector('article')
    if (article) mark(article, list)
    install(list)
  },
}
