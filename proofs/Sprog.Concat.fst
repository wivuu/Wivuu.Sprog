/// Model of the Concat extensions in Sprog/SpanExtensions.cs.
///
/// This covers which characters end up where. It says nothing about the unsafe
/// pointers that the C# uses to reach the source span.
module Sprog.Concat

open FStar.Seq
open Sprog.Parser

/// source.CopyTo(destination), which throws if the destination is too short
let copy_to (source: buffer) (destination: buffer{length source <= length destination})
  : r: buffer{length r == length destination}
  = append source (slice destination (length source) (length destination))

/// Concat(ReadOnlySpan<char>, char). string.Create passes a zeroed destination.
let concat_span_char (input: buffer) (value: char)
  : Pure buffer (requires True) (ensures fun r -> r `equal` snoc input value)
  = let destination = create (length input + 1) nul in
    let destination = copy_to input destination in
    upd destination (length destination - 1) value

/// Concat(char, ReadOnlySpan<char>)
let concat_char_span (input: char) (value: buffer)
  : Pure buffer (requires True) (ensures fun r -> r `equal` cons input value)
  = let destination = create (length value + 1) nul in
    let destination = upd destination 0 input in
    append (slice destination 0 1)
           (copy_to value (slice destination 1 (length destination)))

/// Take(out char) undoes Concat(char, span)
let take_concat (c: char) (b: buffer)
  : Lemma (take_one (concat_char_span c b) == (c, b))
  = lemma_eq_intro (snd (take_one (concat_char_span c b))) b
