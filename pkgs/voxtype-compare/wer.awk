# Word error rate of ENVIRON["HYP"] against the reference ENVIRON["REF"]: prints
# "<errors> <reference words>", errors being the word-level Levenshtein distance.
# Both are normalized first: lowercase, apostrophes dropped (don't = dont),
# other punctuation a word break, whitespace collapsed.
function words(s, w) {
  s = tolower(s)
  gsub(/['’]/, "", s)
  gsub(/[[:punct:]]/, " ", s)
  return split(s, w)
}
BEGIN {
  n = words(ENVIRON["REF"], r)
  m = words(ENVIRON["HYP"], h)
  for (j = 0; j <= m; j++) prev[j] = j
  for (i = 1; i <= n; i++) {
    cur[0] = i
    for (j = 1; j <= m; j++) {
      best = prev[j - 1] + (r[i] != h[j])
      if (prev[j] + 1 < best) best = prev[j] + 1
      if (cur[j - 1] + 1 < best) best = cur[j - 1] + 1
      cur[j] = best
    }
    for (j = 0; j <= m; j++) prev[j] = cur[j]
  }
  print prev[m], n
}
