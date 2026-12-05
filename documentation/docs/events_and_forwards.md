#  Events & Forwards

MatchZy contains an event-logging system (heavily inspired by Get5) that logs many details about what is happening in the game.

## HTTP

To receive MatchZy events on a web server, define a [URL for event logging](../configuration#matchzy_remote_log_url). MatchZy
will send all events to the URL as JSON over HTTP. You may add
a [custom HTTP header](../configuration#matchzy_remote_log_header_key) to authenticate your request.

!!! warning "Simple HTTP"

    There is no deduplication or retry-logic for failed requests. It is assumed that a stable connection can be made
    between your game server and the URL at all times.

## Events

OpenAPI documentation of the events sent by MatchZy is available [here](events.html).

### match_phase (not in Get5)

What the match is doing, sent when it changes and again every 30 seconds while a map is live, e.g. for the web panel to
mute / unmute the teams on their voice servers:

```json
{ "event": "match_phase", "matchid": 14272, "map_number": 0, "phase": "tactical_timeout", "team": "team1", "round_number": 7 }
```

`phase` is one of:

- `live`: rounds being played.
- `technical_pause`: a technical pause in effect: called by a team (`.tech`, `.pause`), from the panel (`matchzy_pause`)
  or by an admin (`.forcepause`), after a round restore, or a pause of the game not made by MatchZy.
- `tactical_timeout`
- `halftime`, also the pause at a side switch with `mp_halftime_pausetimer` / `mp_overtime_halftime_pausetimer`.
- `overtime_break`: freeze time before an overtime (after regulation, and between overtimes).
- `none`: no live map (warmup, veto, knife round, end of the map).

A pause only takes effect at freeze time: until then the phase stays `live`. `team` is the team that called the pause or
timeout (`team1` / `team2`), `none` otherwise.
