local function report()
    local t = mp.get_property_number("time-pos")
    local duration = mp.get_property_number("duration", 0)
    if t then mp.msg.info("SM_POS " .. t .. " " .. duration) end
end
mp.add_periodic_timer(2, report)
mp.register_event("playback-restart", report)
mp.add_hook("on_unload", 10, report)
mp.register_event("end-file", function(evt)
    mp.msg.info("SM_END " .. evt.reason)
end)
mp.add_forced_key_binding("a", "sm-audio", function() mp.command("osd-msg cycle audio") end)
mp.add_forced_key_binding("s", "sm-subs", function() mp.command("osd-msg cycle sub") end)
