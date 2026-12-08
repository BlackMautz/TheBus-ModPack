-- BusStopRadar UE4SS Mod
-- Reads nearby BP_BusStop_C actors and writes stops.json for the external window.

local modDir = debug.getinfo(1, "S").source:match("^@?(.*)[\\/]Scripts[\\/]")
local ipcDir = modDir .. "\\ipc"
os.execute('mkdir "' .. ipcDir .. '" 2>nul')

local stopsFile = ipcDir .. "\\stops.json"
local inWorld = false
local lastBus = nil
local nearStops = {}
local visitedStops = {}
local onboardSet = {}
local everBoardedSet = {}
local ticketedSet = {}
local boardedTotal = 0
local alightedTotal = 0
local maxOnboard = 0
local ticketsSold = 0
local lastTourSig = ""
local leftBehindBase = 0
local wheelChar = ""
local debugGlowEnabled = false
local debugGlowMarkers = {} -- npcAddr -> { light, text }

local function clearDebugGlow()
    for addr, m in pairs(debugGlowMarkers) do
        if m.light and m.light:IsValid() then
            pcall(function() m.light:K2_DestroyComponent(m.light) end)
        end
        if m.text and m.text:IsValid() then
            pcall(function() m.text:K2_DestroyComponent(m.text) end)
        end
        debugGlowMarkers[addr] = nil
    end
end

local function updateDebugGlowForNpc(npc, npcAddr, stopName, distStopM, camYaw)
    local m = debugGlowMarkers[npcAddr]
    if not m then
        m = { light = nil, text = nil }
        pcall(function()
            local plClass = StaticFindObject("/Script/Engine.PointLightComponent")
            if plClass and plClass:IsValid() then
                local pl = npc:AddComponentByClass(
                    plClass,
                    false,
                    {
                        Rotation = { X = 0.0, Y = 0.0, Z = 0.0, W = 1.0 },
                        Translation = { X = 0.0, Y = 0.0, Z = 130.0 },
                        Scale3D = { X = 1.0, Y = 1.0, Z = 1.0 }
                    },
                    false
                )
                if pl and pl:IsValid() then
                    pcall(function() pl:SetIntensity(80000.0) end)
                    pcall(function() pl:SetAttenuationRadius(650.0) end)
                    pcall(function() pl:SetLightColor({ R = 1.0, G = 0.0, B = 1.0, A = 1.0 }, true) end)
                    pcall(function() pl:SetCastShadows(false) end)
                    m.light = pl
                end
            end
        end)
        pcall(function()
            local tcClass = StaticFindObject("/Script/Engine.TextRenderComponent")
            if tcClass and tcClass:IsValid() then
                local tr = npc:AddComponentByClass(
                    tcClass,
                    false,
                    {
                        Rotation = { X = 0.0, Y = 0.0, Z = 0.0, W = 1.0 },
                        Translation = { X = 0.0, Y = 0.0, Z = 260.0 },
                        Scale3D = { X = 1.0, Y = 1.0, Z = 1.0 }
                    },
                    false
                )
                if tr and tr:IsValid() then
                    pcall(function() tr:SetHorizontalAlignment(1) end)
                    pcall(function() tr:SetWorldSize(22.0) end)
                    pcall(function() tr:SetCastShadow(false) end)
                    pcall(function() tr:SetTextRenderColor({ R = 255, G = 0, B = 255, A = 255 }) end)
                    m.text = tr
                end
            end
        end)
        debugGlowMarkers[npcAddr] = m
        print(string.format("[BusStopRadar][DEBUG-F8] Highlighted waiting NPC %s -> Stop='%s' (%dm)\n", npc:GetFullName(), tostring(stopName), distStopM))
    end
    if m.text and m.text:IsValid() then
        pcall(function() m.text:K2_SetText(FText(string.format("DEBUG PAX (%dm)\n%s", distStopM, tostring(stopName)))) end)
        if camYaw then
            pcall(function() m.text:K2_SetWorldRotation({ Pitch = 0.0, Yaw = camYaw + 180.0, Roll = 0.0 }, false, {}, true) end)
        end
    end
end

local function getMyBus()
    local pc = FindFirstOf("PlayerController")
    if pc and pc:IsValid() then
        local okP, pawn = pcall(function() return pc.Pawn end)
        if okP and pawn and pawn:IsValid() then
            local fn = pawn:GetFullName()
            if not string.find(fn, "PlayerCharacter", 1, true) then
                lastBus = pawn
            end
        end
    end
    if lastBus and lastBus:IsValid() then
        return lastBus
    end
    return nil
end

local function escapeJson(s)
    if s == nil then return "" end
    s = tostring(s)
    s = s:gsub("\\", "\\\\"):gsub('"', '\\"'):gsub("\n", " "):gsub("\r", "")
    return s
end

local function dist3D(a, b)
    local dx = (a.X or 0) - (b.X or 0)
    local dy = (a.Y or 0) - (b.Y or 0)
    local dz = (a.Z or 0) - (b.Z or 0)
    return math.sqrt(dx * dx + dy * dy + dz * dz)
end

local function extractWagonFromBus(bus)
    local found = ""
    if bus and bus:IsValid() then
        pcall(function()
            if bus["Use Selected Fleet"] == true and bus["Fleet Vehicle"] then
                local fv = bus["Fleet Vehicle"]
                local id = ""
                pcall(function() id = fv.ID:ToString() end)
                if id == "" then pcall(function() id = fv.iD:ToString() end) end
                local d = id:match("(%d+)")
                if d and #d >= 2 then found = d end
            end
        end)
        if found == "" then
            pcall(function()
                local lp = bus["License Plate String"]
                if lp ~= nil then
                    local s = ""
                    pcall(function() s = lp:ToString() end)
                    if s == "" and type(lp) == "string" then s = lp end
                    local d = s:match("(%d+)")
                    if d and #d >= 2 then found = d end
                end
            end)
        end
        if found == "" then
            pcall(function()
                local rv = bus["RandomVehicleID"]
                if type(rv) == "number" and rv > 0 then found = tostring(math.floor(rv)) end
            end)
        end
    end
    return found
end

local function updateBusStops()
    if not inWorld then return end
    local stops = FindAllOf("BP_BusStop_C")
    if not stops then return end

    -- Collect valid stops and their locations
    local stopEntries = {}
    for _, stop in ipairs(stops) do
        if stop and stop:IsValid() then
            local okName, stopName = pcall(function() return stop["Stop Name"]:ToString() end)
            local okDist, dist     = pcall(function() return stop["Distance To Player"] end)
            local okRoute, onRoute = pcall(function() return stop["Stop On Route"] end)
            local okLoc, loc       = pcall(function() return stop:K2_GetActorLocation() end)

            if okName and stopName and stopName ~= "None" and stopName ~= "" then
                local dMeters = 999999
                if okDist and type(dist) == "number" then
                    dMeters = math.floor((dist / 100.0) + 0.5)
                end
                table.insert(stopEntries, {
                    addr    = stop:GetAddress(),
                    name    = stopName,
                    distM   = dMeters,
                    onRoute = (okRoute and onRoute == true) or false,
                    loc     = (okLoc and loc) or nil,
                    pax     = 0,
                    tickets = 0
                })
            end
        end
    end

    -- Assign waiting NPCs strictly belonging to MY bus (Bus to Take == myBus)
    -- and track onboard / boarded / alighted / tickets sold on MY bus
        local evByStop = {}
    local seenEvt = {}
    local function addEv(obj)
        if not obj or not obj:IsValid() then return end
        local fn = ""
        pcall(function() fn = obj:GetFullName() end)
        if fn == "" or seenEvt[fn] then return end
        seenEvt[fn] = true
        local cls = ""
        pcall(function() cls = obj:GetClass():GetFName():ToString() end)
        local cl = (cls .. " " .. fn):lower()
        if cl:find("wcdefect", 1, true) or cl:find("wlandefect", 1, true) then return end
        local evType = "einsatz"
        if cl:find("fire", 1, true) or cl:find("feuer", 1, true) or cl:find("brand", 1, true) then evType = "feuer"
        elseif cl:find("radar", 1, true) or cl:find("blitzer", 1, true) or cl:find("speed", 1, true) then evType = "blitzer"
        elseif cl:find("police", 1, true) or cl:find("polizei", 1, true) or cl:find("control", 1, true) then evType = "polizei"
        elseif cl:find("construct", 1, true) or cl:find("baustell", 1, true) or cl:find("roadwork", 1, true) then evType = "baustelle"
        elseif cl:find("accident", 1, true) or cl:find("crash", 1, true) or cl:find("unfall", 1, true) then evType = "unfall"
        elseif cl:find("ambul", 1, true) or cl:find("rettung", 1, true) or cl:find("medic", 1, true) then evType = "rettung"
        end
        pcall(function()
            local eloc = obj:K2_GetActorLocation()
            if eloc then
                local bestStop, bestD = "", 12000.0
                for _, s in ipairs(stopEntries) do
                    if s.loc then
                        local d = dist3D(eloc, s.loc)
                        if d < bestD then bestD = d; bestStop = s.name end
                    end
                end
                if bestStop ~= "" and not evByStop[bestStop] then evByStop[bestStop] = evType end
            end
        end)
    end
    pcall(function()
        local gem = FindFirstOf("BP_TheBus_GameEventManager_C")
        if gem and gem:IsValid() and gem["Game Events"] then
            gem["Game Events"]:ForEach(function(_, el) pcall(function() addEv(el:get()) end) end)
        end
    end)
    pcall(function()
        local gs = FindFirstOf("TMLGameState")
        if gs and gs:IsValid() and gs["ActiveLiveEvents"] then
            gs["ActiveLiveEvents"]:ForEach(function(_, el) pcall(function() addEv(el:get()) end) end)
        end
    end)

    local myBus = getMyBus()
    local myBusAddr = myBus and myBus:GetAddress() or nil
    local curOnboard = {}
    local onboardCount = 0
    local alightingByStop = {}
    local curWaitingDebug = {}
    local debugCamYaw = nil
    if debugGlowEnabled then
        pcall(function()
            local pc = FindFirstOf("PlayerController")
            if pc and pc:IsValid() and pc.PlayerCameraManager and pc.PlayerCameraManager:IsValid() then
                debugCamYaw = pc.PlayerCameraManager:GetCameraRotation().Yaw
            end
        end)
    end
    local npcs = FindAllOf("BP_ModularCharacterNPC_C")
    if npcs and myBusAddr then
        for _, npc in ipairs(npcs) do
            if npc and npc:IsValid() then
                local npcAddr = npc:GetAddress()
                local okEnter, shouldEnter = pcall(function() return npc["Should Enter"] end)
                local okSeat, seatIdx      = pcall(function() return npc["Seat Index"] end)
                local okBus, busObj        = pcall(function() return npc["Bus to Take"] end)
                local okLoc, npcLoc        = pcall(function() return npc:K2_GetActorLocation() end)

                local okAtt, attachParent  = pcall(function() return npc:GetAttachParentActor() end)
                local isAttachedToBus      = okAtt and attachParent and attachParent:IsValid()
                local isAttachedToMyBus    = isAttachedToBus and (attachParent:GetAddress() == myBusAddr)
                local isMyBus = okBus and busObj and busObj:IsValid() and (busObj:GetAddress() == myBusAddr)

                local okPdo, pdo = pcall(function() return npc["PassengerDataObj"] end)
                local validPdo = okPdo and pdo and pdo:IsValid()
                local busEntered = false
                if validPdo then
                    local okBe, be = pcall(function() return pdo["Bus Entered"] end)
                    if okBe and be == true then busEntered = true end
                end

                local isInMyBus = isAttachedToMyBus

                if isInMyBus or isMyBus then
                    local okBought, bought = pcall(function() return npc["Bought Ticket"] end)
                    if okBought and bought == true and not ticketedSet[npcAddr] then
                        ticketedSet[npcAddr] = true
                        ticketsSold = ticketsSold + 1
                    end
                end

                if isInMyBus then
                    curOnboard[npcAddr] = true
                    everBoardedSet[npcAddr] = true
                    onboardCount = onboardCount + 1
                    if not onboardSet[npcAddr] then
                        boardedTotal = boardedTotal + 1
                    end
                    if validPdo then
                        pcall(function()
                            local bst = pdo["Bus Stop To"]
                            if bst then
                                local dName = ""
                                pcall(function() dName = bst.StopName:ToString() end)
                                if dName == "" then pcall(function() dName = bst["Stop Name"]:ToString() end) end
                                if dName == "" then pcall(function() dName = bst.Name:ToString() end) end
                                if dName ~= "" and dName ~= "None" then
                                    alightingByStop[dName] = (alightingByStop[dName] or 0) + 1
                                end
                            end
                        end)
                    end
                end

                local isWaiting = isMyBus and (not isInMyBus) and (not everBoardedSet[npcAddr]) and (not busEntered) and (not isAttachedToBus) and (okEnter and shouldEnter == true) and (not okSeat or type(seatIdx) ~= "number" or seatIdx < 0)
                if isWaiting and okLoc and npcLoc then
                    local bestRouteStop = nil
                    local bestRouteDist = 3500.0
                    local bestAnyStop = nil
                    local bestAnyDist = 3500.0
                    for _, s in ipairs(stopEntries) do
                        if s.loc then
                            local d = dist3D(npcLoc, s.loc)
                            if s.onRoute and d < bestRouteDist then
                                bestRouteDist = d
                                bestRouteStop = s
                            end
                            if d < bestAnyDist then
                                bestAnyDist = d
                                bestAnyStop = s
                            end
                        end
                    end
                    local chosen = bestRouteStop or bestAnyStop
                    if chosen then
                        chosen.pax = chosen.pax + 1
                        if debugGlowEnabled then
                            curWaitingDebug[npcAddr] = true
                            local dStopM = chosen.loc and math.floor(dist3D(npcLoc, chosen.loc) / 100.0 + 0.5) or -1
                            updateDebugGlowForNpc(npc, npcAddr, chosen.name, dStopM, debugCamYaw)
                        end
                        local okPdo, pdo = pcall(function() return npc["PassengerDataObj"] end)
                        if okPdo and pdo and pdo:IsValid() then
                            local okWtb, wtb = pcall(function() return pdo["Wants Ticket Buy"] end)
                            if okWtb and wtb == true then
                                chosen.tickets = chosen.tickets + 1
                            end
                        end
                    end
                end
            end
        end
        for prevAddr, _ in pairs(onboardSet) do
            if not curOnboard[prevAddr] then
                alightedTotal = alightedTotal + 1
            end
        end
        onboardSet = curOnboard
        if onboardCount > maxOnboard then
            maxOnboard = onboardCount
        end
    end

    if debugGlowEnabled then
        for addr, m in pairs(debugGlowMarkers) do
            if not curWaitingDebug[addr] then
                if m.light and m.light:IsValid() then pcall(function() m.light:K2_DestroyComponent(m.light) end) end
                if m.text and m.text:IsValid() then pcall(function() m.text:K2_DestroyComponent(m.text) end) end
                debugGlowMarkers[addr] = nil
            end
        end
    elseif next(debugGlowMarkers) ~= nil then
        clearDebugGlow()
    end

    local routeList = {}
    for _, s in ipairs(stopEntries) do
        if s.onRoute then
            if s.distM <= 20 then
                nearStops[s.addr] = true
            elseif nearStops[s.addr] and s.distM > 30 and s.pax == 0 then
                visitedStops[s.addr] = true
            end
            if not visitedStops[s.addr] then
                table.insert(routeList, s)
            end
        else
            nearStops[s.addr] = nil
            visitedStops[s.addr] = nil
        end
    end
    table.sort(routeList, function(a, b) return a.distM < b.distM end)

    local items = {}
    local maxCount = math.min(#routeList, 12)
    for i = 1, maxCount do
        local s = routeList[i]
        table.insert(items, string.format(
            '{"name":"%s","distM":%d,"onRoute":%s,"pax":%d,"tickets":%d}',
            escapeJson(s.name),
            s.distM,
            tostring(s.onRoute),
            s.pax,
            s.tickets
        ))
    end

    local function formatDateTimeHM(dt)
        if not dt then return "" end
        local okHM, h, m = pcall(function() return dt.Hour, dt.Minute end)
        if okHM and type(h) == "number" and type(m) == "number" then
            return string.format("%02d:%02d", h, m)
        end
        local okT, ticks = pcall(function() return dt.Ticks end)
        if okT and type(ticks) == "number" and ticks > 0 then
            local sec = math.floor((ticks / 10000000) % 86400)
            local hh = math.floor(sec / 3600)
            local mm = math.floor((sec % 3600) / 60)
            return string.format("%02d:%02d", hh, mm)
        end
        return ""
    end

    local tourStops = {}
    local tourStopNames = {}
    local tourStopMeta = {}
    local curIdx = 0
    local tourFinished = false
    local stopRequested = false
    local ticketQueue = 0
    local realLine = ""
    local myBusName = ""
    local myBusFull = ""
    local myLoc = nil
        local myWagon = ""
    local gamePaused = false
    local wheelReq = false
    local leftBehindTotal = 0
    local accCount = 0
    local propCount = 0
    local brakeCount = 0
    local speedCount = 0
    pcall(function()
        local pc = FindFirstOf("PlayerController")
        if pc and pc:IsValid() then
            gamePaused = (pc["Pause Game"] == true) or (pc["Client Game Paused"] == true)
        end
    end)
    if myBusAddr then
        myWagon = extractWagonFromBus(myBus)
        pcall(function() wheelReq = (myBus["WheelchairRequest"] == true) or (myBus["SeniorRequest"] == true) end)
        pcall(function() local v = myBus["Accidents"]; if type(v) == "number" then accCount = math.floor(v) end end)
        pcall(function() local v = myBus["Property Damages"]; if type(v) == "number" then propCount = math.floor(v) end end)
        pcall(function() local v = myBus["Extreme Brakes"]; if type(v) == "number" then brakeCount = math.floor(v) end end)
        pcall(function() local v = myBus["Radar Control Speedings"]; if type(v) == "number" then speedCount = math.floor(v) end end)
        pcall(function()
            local pm = myBus["BP_PassengerModule"]
            if pm and pm:IsValid() then
                local lb = pm["Number of People Left Behind"]
                if type(lb) == "number" then leftBehindTotal = math.floor(lb) end
            end
        end)
        pcall(function() myBusName = myBus:GetClass():GetFName():ToString() end)
        pcall(function() myBusFull = myBus:GetFName():ToString() end)
        pcall(function() myLoc = myBus:K2_GetActorLocation() end)
        pcall(function()
            local sr = myBus["StopRequest"]
            if sr and sr:IsValid() then
                local okV, vis = pcall(function() return sr:IsVisible() end)
                if okV and vis == true then stopRequested = true end
            end
        end)
        local bls = FindAllOf("BP_TheBus_BusLogic_C")
        if bls then
            for _, bl in ipairs(bls) do
                if bl and bl:IsValid() then
                    local okO, outer = pcall(function() return bl:GetOuter() end)
                    if okO and outer and outer:IsValid() and outer:GetAddress() == myBusAddr then
                        pcall(function()
                            local tbq = bl["Ticket Buying Queue"]
                            if tbq then
                                local okN, n = pcall(function() return tbq:GetArrayNum() end)
                                if okN and type(n) == "number" then ticketQueue = n end
                            end
                            local cts = bl["Current Ticket Sale"]
                            if cts and cts:IsValid() and ticketQueue == 0 then
                                ticketQueue = 1
                            end
                        end)
                        pcall(function()
                            local di = bl["Display Info"]
                            if di then
                                for _, k in ipairs({"Line", "LineNumber", "LineName"}) do
                                    local okV, v = pcall(function() return di[k] end)
                                    if okV and v ~= nil then
                                        local s = ""
                                        pcall(function() s = v:ToString() end)
                                        if s == "" then s = tostring(v) end
                                        if s ~= "" and s ~= "None" and not string.find(s, "userdata", 1, true) then
                                            realLine = s
                                            break
                                        end
                                    end
                                end
                            end
                        end)
                        local okTi, ti = pcall(function() return bl["Bus Trip Info"] end)
                        if okTi and ti then
                            if realLine == "" then
                                pcall(function()
                                    local ri = ti.RouteIdent
                                    if ri then
                                        for _, k in ipairs({"Line", "LineName", "LineNumber"}) do
                                            local okV, v = pcall(function() return ri[k] end)
                                            if okV and v ~= nil then
                                                local s = ""
                                                pcall(function() s = v:ToString() end)
                                                if s == "" then s = tostring(v) end
                                                if s ~= "" and s ~= "None" and not string.find(s, "userdata", 1, true) then
                                                    realLine = s
                                                    break
                                                end
                                            end
                                        end
                                    end
                                end)
                            end
                            if realLine == "" then
                                pcall(function()
                                    local rObj = ti.Route
                                    if rObj and rObj:IsValid() then
                                        for _, k in ipairs({"Line", "LineName", "LineNumber", "Name"}) do
                                            local okV, v = pcall(function() return rObj[k] end)
                                            if okV and v ~= nil then
                                                local s = ""
                                                pcall(function() s = v:ToString() end)
                                                if s == "" then s = tostring(v) end
                                                if s ~= "" and s ~= "None" and not string.find(s, "userdata", 1, true) then
                                                    realLine = s
                                                    break
                                                end
                                            end
                                        end
                                    end
                                end)
                            end
                            local okC, ci = pcall(function() return ti.CurrentStopIndex end)
                            if okC and type(ci) == "number" then curIdx = ci end
                            pcall(function()
                                local wishIdx = bl["Passenger Stop Wish Last Stop Index"]
                                if type(wishIdx) == "number" and wishIdx >= 0 and wishIdx == curIdx then
                                    stopRequested = true
                                end
                            end)
                            local okFin, fin = pcall(function() return ti.Finished end)
                            if okFin and fin == true then tourFinished = true end
                            local okStops, stopsArr = pcall(function() return ti.Stops end)
                            if okStops and stopsArr and (not okFin or fin == false) then
                                stopsArr:ForEach(function(idx, elem)
                                    local okG, st = pcall(function() return elem:get() end)
                                    if okG and st then
                                        local sName = ""
                                        local sDist = -1
                                        local sArr = ""
                                        local sDep = ""
                                        local sPos = nil
                                        pcall(function()
                                            local info = st.RouteStopInfo
                                            if info and info:IsValid() then
                                                pcall(function() sName = info.StopName:ToString() end)
                                                pcall(function()
                                                    if type(info.DistanceInMeters) == "number" and info.DistanceInMeters > 0 then
                                                        sDist = math.floor(info.DistanceInMeters + 0.5)
                                                    end
                                                end)
                                                pcall(function() sPos = info.WorldPosition end)
                                            end
                                        end)
                                        pcall(function() sArr = formatDateTimeHM(st.ArrivalTime) end)
                                        pcall(function() sDep = formatDateTimeHM(st.DepartureTime) end)
                                        if sName ~= "" and sName ~= "None" then
                                            table.insert(tourStopNames, sName)
                                            tourStopMeta[idx - 1] = { name = sName, arr = sArr, dep = sDep }
                                            local matchedPax = 0
                                            local matchedTickets = 0
                                            local bestDist = -1
                                            for _, se in ipairs(stopEntries) do
                                                if se.onRoute and se.name == sName then
                                                    matchedPax = matchedPax + se.pax
                                                    matchedTickets = matchedTickets + (se.tickets or 0)
                                                    if bestDist == -1 or se.distM < bestDist then bestDist = se.distM end
                                                end
                                            end
                                            if bestDist >= 0 then
                                                sDist = bestDist
                                            elseif sPos and myLoc then
                                                pcall(function() sDist = math.floor(dist3D(myLoc, sPos) / 100.0 + 0.5) end)
                                            end
                                            local outCnt = alightingByStop[sName] or 0
                                            table.insert(tourStops, string.format(
                                                '{"idx":%d,"name":"%s","arr":"%s","dep":"%s","distM":%d,"pax":%d,"tickets":%d,"out":%d,"ev":"%s"}',
                                                idx - 1,
                                                escapeJson(sName),
                                                escapeJson(sArr),
                                                escapeJson(sDep),
                                                sDist,
                                                matchedPax,
                                                matchedTickets,
                                                outCnt,
                                                escapeJson(evByStop[sName] or "")
                                            ))
                                        end
                                    end
                                end)
                            end
                        end
                        break
                    end
                end
            end
        end
    end

    local atronLine = ""
    local atronTime = ""
    local atronOffset = ""
    local atronStops = {}

    local allNms = FindAllOf("UMG_TB_NAtron_Main_C")
    local nm = nil
    if allNms then
        local curMeta  = tourStopMeta[curIdx]
        local nextMeta = tourStopMeta[curIdx + 1]
        local bestScore = -1
        for _, cand in ipairs(allNms) do
            if cand and cand:IsValid() then
                local score = 0
                if myBusFull ~= "" then
                    local okFn, fn = pcall(function() return cand:GetFullName() end)
                    if okFn and fn and string.find(fn, myBusFull, 1, true) then
                        score = score + 200
                    end
                end
                if curMeta then
                    local b0Name, b0Time, b1Name = "", "", ""
                    pcall(function()
                        local b0 = cand["UMG_TB_NAtron_Scroll_List_Button"]
                        if b0 and b0:IsValid() then
                            pcall(function() b0Name = b0.TextName:GetText():ToString() end)
                            pcall(function() b0Time = b0.TextTime:GetText():ToString() end)
                        end
                    end)
                    pcall(function()
                        local b1 = cand["UMG_TB_NAtron_Scroll_List_Button_1"]
                        if b1 and b1:IsValid() then
                            pcall(function() b1Name = b1.TextName:GetText():ToString() end)
                        end
                    end)
                    if b0Name == curMeta.name then
                        score = score + 30
                        if b0Time == curMeta.arr or b0Time == curMeta.dep then
                            score = score + 100
                        end
                    end
                    if nextMeta and b1Name == nextMeta.name then
                        score = score + 50
                    end
                end
                if score > bestScore then
                    bestScore = score
                    nm = cand
                end
            end
        end
    end
    if not nm then nm = FindFirstOf("UMG_TB_NAtron_Main_C") end

    if nm and nm:IsValid() then
        pcall(function()
            local ti = nm["UMG_TB_NAtron_Time_Icons"]
            if ti and ti:IsValid() then
                pcall(function() atronLine = ti.TopLeftText:GetText():ToString() end)
                pcall(function() atronTime = ti.TextTime:GetText():ToString() end)
                pcall(function() atronOffset = ti.TextTimeOffset:GetText():ToString() end)
            end
        end)
        local btnNames = {
            "UMG_TB_NAtron_Scroll_List_Button",
            "UMG_TB_NAtron_Scroll_List_Button_1",
            "UMG_TB_NAtron_Scroll_List_Button_2",
            "UMG_TB_NAtron_Scroll_List_Button_3",
            "UMG_TB_NAtron_Scroll_List_Button_4"
        }
        for _, bName in ipairs(btnNames) do
            local okB, btn = pcall(function() return nm[bName] end)
            if okB and btn and btn:IsValid() then
                local sName, sTime = "", ""
                pcall(function() sName = btn.TextName:GetText():ToString() end)
                pcall(function() sTime = btn.TextTime:GetText():ToString() end)
                if sName and sName ~= "" then
                    local matchedDist = -1
                    local matchedPax = 0
                    for _, se in ipairs(stopEntries) do
                        if se.onRoute and se.name == sName then
                            if matchedDist == -1 or se.distM < matchedDist then
                                matchedDist = se.distM
                            end
                            matchedPax = matchedPax + se.pax
                        end
                    end
                    table.insert(atronStops, string.format(
                        '{"name":"%s","time":"%s","distM":%d,"pax":%d}',
                        escapeJson(sName),
                        escapeJson(sTime),
                        matchedDist,
                        matchedPax
                    ))
                end
            end
        end
    end

    if #tourStopNames > 0 then
        local firstDep = (tourStopMeta[1] and (tourStopMeta[1].dep ~= "" and tourStopMeta[1].dep or tourStopMeta[1].arr)) or ""
        local sig = tostring(myBusAddr or "") .. "|" .. tourStopNames[1] .. "|" .. tourStopNames[#tourStopNames] .. "|" .. tostring(#tourStopNames) .. "|" .. firstDep
        if lastTourSig ~= "" and sig ~= lastTourSig then
            boardedTotal = onboardCount
            alightedTotal = 0
            maxOnboard = onboardCount
            ticketsSold = 0
            leftBehindBase = leftBehindTotal
            ticketedSet = {}
            everBoardedSet = {}
            for k, _ in pairs(curOnboard) do everBoardedSet[k] = true end
        end
        lastTourSig = sig
    elseif lastTourSig ~= "" then
        boardedTotal = 0
        alightedTotal = 0
        maxOnboard = 0
        ticketsSold = 0
            leftBehindBase = leftBehindTotal
        ticketedSet = {}
        everBoardedSet = {}
        lastTourSig = ""
    end

    local mapName = ""
    pcall(function()
        local gs = FindFirstOf("TMLGameState")
        if gs and gs:IsValid() then
            local op = gs.OperatingPlan
            if op and op:IsValid() then
                local am = op.AssignedMapName
                if am then
                    local s = am:ToString()
                    if s and s ~= "" and s ~= "None" then mapName = s end
                end
            end
        end
    end)
    if mapName == "" and myBus and myBus:IsValid() then
        pcall(function()
            local fn = myBus:GetFullName()
            local m = fn:match("/Maps/([^/]+)/")
            if not m then m = fn:match("/([^/]+)%.[^:%.]+:PersistentLevel") end
            if m and m ~= "" then mapName = m end
        end)
    end

    local finalLine = (realLine ~= "") and realLine or atronLine
    local f = io.open(stopsFile, "w")
    if f then
        f:write(string.format(
            '{"inWorld":true,"map":"%s","bus":"%s","wagon":"%s","gamePaused":%s,"line":"%s","time":"%s","offset":"%s","curIdx":%d,"stats":{"onboard":%d,"boarded":%d,"alighted":%d,"maxOnboard":%d,"tickets":%d,"ticketQueue":%d,"stopReq":%s,"finished":%s,"wheelReq":%s,"leftBehind":%d,"accidents":%d,"propDamages":%d,"brakes":%d,"speedings":%d},"tourStops":[%s],"atronStops":[%s],"stops":[%s]}',
            escapeJson(mapName),
            escapeJson(myBusName),
            escapeJson(myWagon),
            tostring(gamePaused),
            escapeJson(finalLine),
            escapeJson(atronTime),
            escapeJson(atronOffset),
            curIdx,
            onboardCount,
            boardedTotal,
            alightedTotal,
            maxOnboard,
            ticketsSold,
            ticketQueue,
            tostring(stopRequested),
            tostring(tourFinished),
            tostring(wheelReq),
            math.max(0, leftBehindTotal - leftBehindBase),
            accCount,
            propCount,
            brakeCount,
            speedCount,
            table.concat(tourStops, ","),
            table.concat(atronStops, ","),
            table.concat(items, ",")
        ))
        f:close()
    end
end



RegisterHook("/Script/Engine.PlayerController:ClientRestart", function(Context)
    inWorld = true
end)

local lastUpdErr = ""
local inRadarTick = false
LoopAsync(800, function()
    if not inRadarTick then
        inRadarTick = true
        ExecuteInGameThread(function()
            if not inWorld then
                if getMyBus() ~= nil then inWorld = true end
            end
            if inWorld then
                local ok, err = pcall(updateBusStops)
            if not ok and tostring(err) ~= lastUpdErr then
                lastUpdErr = tostring(err)
                print("[BusStopRadar] updateBusStops ERR: " .. lastUpdErr .. "\n")
            end
            end
            inRadarTick = false
        end)
    end
    return false
end)

RegisterKeyBind(Key.F8, function()
    ExecuteInGameThread(function()
        debugGlowEnabled = not debugGlowEnabled
        if not debugGlowEnabled then
            clearDebugGlow()
        end
        print("[BusStopRadar][DEBUG-F8] NPC-Leucht-Debug = " .. tostring(debugGlowEnabled) .. "\n")
    end)
end)

RegisterKeyBind(Key.F7, function()
    ExecuteInGameThread(function()
        print("[BusStopRadar][F7] === Inspecting nearest BP_BusStop_C & Passengers ===\n")
        local stops = FindAllOf("BP_BusStop_C")
        if stops then
            local nearest = nil
            local bestD = 99999999
            for _, s in ipairs(stops) do
                if s and s:IsValid() then
                    local okD, d = pcall(function() return s["Distance To Player"] end)
                    if okD and type(d) == "number" and d < bestD then
                        bestD = d
                        nearest = s
                    end
                end
            end
            if nearest then
                local okN, n = pcall(function() return nearest["Stop Name"]:ToString() end)
                print(string.format("[BusStopRadar][F7] Nearest Stop: %s (dist=%.1f)\n", tostring(n), bestD))
                local cls = nearest:GetClass()
                cls:ForEachProperty(function(p)
                    local pType = p:GetClass():GetFName():ToString()
                    local pName = p:GetFName():ToString()
                    if pType == "ArrayProperty" or pType == "MapProperty" then
                        local okA, val = pcall(function() return nearest[pName] end)
                        if okA and val then
                            local cnt = -1
                            pcall(function() cnt = val:GetArrayNum() end)
                            if cnt == -1 then pcall(function() cnt = #val end) end
                            print(string.format("[BusStopRadar][F7]   %s (%s) count=%s\n", pName, pType, tostring(cnt)))
                        end
                    end
                end)
            end
        end

        local pm = FindFirstOf("BP_PassengerManager_C")
        if pm and pm:IsValid() then
            local okDbg, dbg = pcall(function() return pm["Debug Info"] end)
            local cnt = -1
            if okDbg and dbg then pcall(function() cnt = dbg:GetArrayNum() end) end
            print(string.format("[BusStopRadar][F7] BP_PassengerManager_C Debug Info count=%s\n", tostring(cnt)))
        end

        local paxList = FindAllOf("GauntletAIBusPassenger")
        print(string.format("[BusStopRadar][F7] GauntletAIBusPassenger count=%d\n", paxList and #paxList or 0))

        local chars = FindAllOf("BP_ModularCharacterNPC_C")
        print(string.format("[BusStopRadar][F7] BP_ModularCharacterNPC_C count=%d\n", chars and #chars or 0))
        if chars then
            if chars[1] and chars[1]:IsValid() then
                chars[1]:GetClass():ForEachProperty(function(p)
                    local pn = p:GetFName():ToString()
                    local pt = p:GetClass():GetFName():ToString()
                    local pl = string.lower(pn)
                    if string.find(pl, "ticket") or string.find(pl, "buy") or string.find(pl, "sell") or string.find(pl, "cash") or string.find(pl, "money") then
                        print(string.format("[BusStopRadar][F7]   NPC_TICKET_PROP: %s (%s)\n", pn, pt))
                    end
                end)
                local okPdo, pdo = pcall(function() return chars[1]["PassengerDataObj"] end)
                if okPdo and pdo and pdo:IsValid() then
                    print("[BusStopRadar][F7]   PassengerDataObj = " .. pdo:GetFullName() .. "\n")
                    pdo:GetClass():ForEachProperty(function(p)
                        print(string.format("[BusStopRadar][F7]     PDO_PROP: %s (%s)\n", p:GetFName():ToString(), p:GetClass():GetFName():ToString()))
                    end)
                end
            end
            local shown = 0
            for _, npc in ipairs(chars) do
                if npc and npc:IsValid() and shown < 10 then
                    shown = shown + 1
                    local okE, e = pcall(function() return npc["Should Enter"] end)
                    local okS, s = pcall(function() return npc["Seat Index"] end)
                    local okF, f = pcall(function() return npc["Route Stop From"] end)
                    local okB, b = pcall(function() return npc["Bus to Take"] end)
                    local okA, a = pcall(function() return npc:GetAttachParentActor() end)
                    print(string.format("[BusStopRadar][F7]   NPC[%d] ShouldEnter=%s | Seat=%s | Attach=%s | Bus=%s\n",
                        shown,
                        tostring(okE and e),
                        tostring(okS and s),
                        (okA and a and a:IsValid()) and a:GetFullName() or "nil",
                        (okB and b and b:IsValid()) and b:GetFullName() or "nil"
                    ))
                end
            end
        end

        local ttClasses = {
            "/Script/Fernbus.Timetable",
            "/Script/Fernbus.TimetableSlot",
            "/Script/Fernbus.TMLGameState"
        }
        for _, cp in ipairs(ttClasses) do
            local cls = StaticFindObject(cp)
            if cls and cls:IsValid() then
                print("[BusStopRadar][F7] === " .. cp .. " ===\n")
                cls:ForEachProperty(function(p)
                    print(string.format("[BusStopRadar][F7]   PROP: %s (%s)\n", p:GetFName():ToString(), p:GetClass():GetFName():ToString()))
                end)
                cls:ForEachFunction(function(f)
                    local params = {}
                    f:ForEachProperty(function(p)
                        table.insert(params, p:GetFName():ToString() .. ":" .. p:GetClass():GetFName():ToString())
                    end)
                    print(string.format("[BusStopRadar][F7]   FUNC: %s(%s)\n", f:GetFName():ToString(), table.concat(params, ", ")))
                end)
            end
        end
        local nm = FindFirstOf("UMG_TB_NAtron_Main_C")
        if nm and nm:IsValid() then
            print("[BusStopRadar][F7] === UMG_TB_NAtron_Main_C GridPanel & Props ===\n")
            local okGp, gp = pcall(function() return nm["GridPanelScrollList"] end)
            if okGp and gp and gp:IsValid() then
                local okCh, ch = pcall(function() return gp:GetAllChildren() end)
                local cnt = "?"
                if okCh and ch then
                    local okN, n = pcall(function() return #ch end)
                    if okN and n then cnt = tostring(n) else
                        local okA, a = pcall(function() return ch:GetArrayNum() end)
                        if okA and a then cnt = tostring(a) else cnt = type(ch) end
                    end
                end
                print(string.format("[BusStopRadar][F7] GridPanelScrollList children ok=%s count=%s\n", tostring(okCh), cnt))
            end
            nm:GetClass():ForEachProperty(function(p)
                local pn = p:GetFName():ToString()
                local pt = p:GetClass():GetFName():ToString()
                if pt == "ArrayProperty" or pt == "MapProperty" or pt == "ObjectProperty" or pt == "StructProperty" then
                    print(string.format("[BusStopRadar][F7]   MAIN_PROP: %s (%s)\n", pn, pt))
                end
            end)
        end
        pcall(function()
            local bus = getMyBus()
            local myAddr = bus and bus:GetAddress() or nil
            local bls = FindAllOf("BP_TheBus_BusLogic_C")
            if bls then
                for _, bl in ipairs(bls) do
                    if bl and bl:IsValid() then
                        local okO, outer = pcall(function() return bl:GetOuter() end)
                        local isMine = (okO and outer and outer:IsValid() and myAddr and outer:GetAddress() == myAddr)
                        if isMine then
                            print("[BusStopRadar][F7] === BL Inheritance Chain Props ===\n")
                            local cls = bl:GetClass()
                            local depth = 0
                            while cls and cls:IsValid() and depth < 5 do
                                local cname = cls:GetFName():ToString()
                                if cname == "ActorComponent" or cname == "Object" then break end
                                print("[BusStopRadar][F7]  Class: " .. cname .. "\n")
                                cls:ForEachProperty(function(p)
                                    print(string.format("[BusStopRadar][F7]    %s (%s)\n", p:GetFName():ToString(), p:GetClass():GetFName():ToString()))
                                end)
                                cls = cls:GetSuperStruct()
                                depth = depth + 1
                            end

                            local okDi, di = pcall(function() return bl["Display Info"] end)
                            if okDi and di then
                                print("[BusStopRadar][F7] === Display Info ===\n")
                                for _, spn in ipairs({"Line", "LineName", "LineNumber", "Destination", "DestinationText", "DestinationLine1", "DestinationLine2", "Route", "Tour"}) do
                                    local okV, v = pcall(function() return di[spn] end)
                                    if okV and v ~= nil then
                                        local s = tostring(v)
                                        pcall(function() s = v:ToString() end)
                                        print(string.format("[BusStopRadar][F7]   DI.%s = %s\n", spn, s))
                                    end
                                end
                            end
                            local okTi, ti = pcall(function() return bl["Bus Trip Info"] end)
                            if okTi and ti then
                                local okCur, curIdx = pcall(function() return ti.CurrentStopIndex end)
                                local okFin, fin = pcall(function() return ti.Finished end)
                                print(string.format("[BusStopRadar][F7] TI cur=%s fin=%s\n", tostring(curIdx), tostring(fin)))
                                pcall(function()
                                    local ri = ti.RouteIdent
                                    if ri then
                                        for _, k in ipairs({"Line", "LineName", "Route", "RouteName", "Name", "ID"}) do
                                            local okV, v = pcall(function() return ri[k] end)
                                            if okV and v ~= nil then
                                                local s = tostring(v); pcall(function() s = v:ToString() end)
                                                print(string.format("[BusStopRadar][F7]   RouteIdent.%s = %s\n", k, s))
                                            end
                                        end
                                    end
                                end)
                                pcall(function()
                                    local rObj = ti.Route
                                    if rObj and rObj:IsValid() then
                                        print("[BusStopRadar][F7] === ti.Route Props ===\n")
                                        rObj:GetClass():ForEachProperty(function(rp)
                                            local rpn = rp:GetFName():ToString()
                                            local okV, v = pcall(function() return rObj[rpn] end)
                                            local s = okV and tostring(v) or "?"
                                            pcall(function() s = v:ToString() end)
                                            print(string.format("[BusStopRadar][F7]   ROUTE.%s (%s) = %s\n", rpn, rp:GetClass():GetFName():ToString(), s))
                                        end)
                                    end
                                end)
                                pcall(function()
                                    local tObj = ti.Tour
                                    if tObj and tObj:IsValid() then
                                        print("[BusStopRadar][F7] === ti.Tour Props ===\n")
                                        tObj:GetClass():ForEachProperty(function(tp)
                                            local tpn = tp:GetFName():ToString()
                                            local okV, v = pcall(function() return tObj[tpn] end)
                                            local s = okV and tostring(v) or "?"
                                            pcall(function() s = v:ToString() end)
                                            print(string.format("[BusStopRadar][F7]   TOUR.%s (%s) = %s\n", tpn, tp:GetClass():GetFName():ToString(), s))
                                        end)
                                    end
                                end)
                            end
                        end
                    end
                end
            end
        end)
    end)
end)

-- Write initial state and launch external window
local f = io.open(stopsFile, "w")
if f then
    f:write('{"inWorld":false,"stops":[]}')
    f:close()
end

os.execute('start "" "' .. modDir .. '\\Menu\\BusStopRadar.exe" -AutoStarted')
print("[BusStopRadar] Mod loaded.\n")
