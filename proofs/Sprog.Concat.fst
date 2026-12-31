/// Model of the Concat extensions in Sprog/SpanExtensions.cs.
module Sprog.Concat

open FStar.Seq
open Sprog.Parser

/// string.Concat(ReadOnlySpan<char>, ReadOnlySpan<char>), as documented
let string_concat (l r: buffer) : buffer = append l r

/// new ReadOnlySpan<char>(in value)
let span_of (value: char) : buffer = create 1 value

/// Concat(ReadOnlySpan<char>, char)
let concat_span_char (input: buffer) (value: char)
  : Pure buffer (requires True) (ensures fun r -> r `equal` snoc input value)
  = string_concat input (span_of value)

/// Concat(char, ReadOnlySpan<char>)
let concat_char_span (input: char) (value: buffer)
  : Pure buffer (requires True) (ensures fun r -> r `equal` cons input value)
  = string_concat (span_of input) value

/// Take(out char) undoes Concat(char, span)
let take_concat (c: char) (b: buffer)
  : Lemma (take_one (concat_char_span c b) == (c, b))
  = lemma_eq_intro (snd (take_one (concat_char_span c b))) b
