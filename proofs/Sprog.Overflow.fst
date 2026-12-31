/// The loops again with C#'s 32-bit int, to show that no arithmetic overflows.
/// I32.add and I32.sub demand a result that fits, so these definitions being
/// accepted is the proof. Each is also shown equal to its unbounded version.
module Sprog.Overflow

open FStar.Seq
open Sprog.Parser
open Sprog.Position

module I32 = FStar.Int32

/// Any .NET string or span has a length that fits in an int. The arithmetic in
/// CalculateLineAndCol needs room for one more, which strings always leave: their
/// maximum length is about half of int.MaxValue.
let max_length : nat = 2147483646

type text = t: buffer{length t <= max_length}

/// Length
let len (b: text) : r: I32.t{I32.v r == length b} = I32.int_to_t (length b)

/// MatchWhile(Predicate)
let rec match_while_loop32 (p: predicate) (b: text) (i: I32.t{0 <= I32.v i /\ I32.v i <= length b})
  : Pure I32.t
    (requires forall (j: nat). j < I32.v i ==> p (index b j))
    (ensures fun n -> I32.v n == match_while_loop p b (length b) (I32.v i))
    (decreases length b - I32.v i)
  = if I32.lt i (len b) && p (index b (I32.v i))
    then match_while_loop32 p b (I32.add i 1l)
    else i

/// CalculateLineAndCol, for a valid [remaining]
let rec calculate_loop32 (t: text) (remaining: I32.t) (prev: text) (line: I32.t)
  : Pure (I32.t & I32.t)
    (requires 0 <= I32.v remaining /\ I32.v remaining <= length t /\
              length prev <= length t /\
              1 <= I32.v line /\ I32.v line <= 1 + (length t - length prev))
    (ensures fun (l, c) ->
      let expected = calculate_loop t (I32.v remaining) prev (I32.v line) in
      I32.v l == fst expected /\ I32.v c == snd expected)
    (decreases length prev)
  = let line_end = skip_while not_newline prev in
    let next = skip_one line_end in
    if length line_end = 0 || I32.lt (len next) remaining then
      let index = I32.sub (len t) remaining in
      let line_start = I32.sub (len t) (len prev) in
      (line, I32.sub (I32.add 1l index) line_start)
    else calculate_loop32 t remaining next (I32.add line 1l)
