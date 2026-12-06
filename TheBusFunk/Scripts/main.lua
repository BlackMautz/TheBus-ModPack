-- TheBusFunk UE4SS Mod
-- Liest echte Live-Daten aus The Bus (Map, Wagennummer/Kennzeichen, Linie, Haltestellen,
-- Verspaetung, Fahrgaeste + echte andere KI-Busse & Haltestellen der Map) fuer funk_state.json.

local modDir = debug.getinfo(1, "S").source:match("^@?(.*)[\\/]Scripts[\\/]")
local ipcDir = modDir .. "\\ipc"
os.execute('mkdir "' .. ipcDir .. '" 2>nul')
local stateFile = ipcDir .. "\\funk_state.json"

local inWorld = false
local lastBus = nil
local inFunkTick = false
local tickCounter = 0
local cachedProxyBuses = {}
local cachedPlanLines = {}
local cachedFleetWagons = {}
local cachedFleetWagonsRaw = {}
local planFleetLoaded = false
local cachedPlanStopsRaw = {}
local cachedLineStopsJson = {}
local cachedTourAssignments = {}
local cachedDepotLoc = nil
local cachedDepotNames = {}
local cachedDepotByLineJson = {}

local function escapeJson(s)
    if s == nil then return "" end
    s = tostring(s)
    s = s:gsub("\\", "\\\\"):gsub('"', '\\"'):gsub("\n", " "):gsub("\r", "")
    return s
end

local function readAnyFieldStr(obj, keys)
    if not obj then return "" end
    for _, k in ipairs(keys) do
        local ok, v = pcall(function() return obj[k] end)
        if ok and v ~= nil then
            local s = ""
            pcall(function() s = v:ToString() end)
            if s == "" and (type(v) == "string" or type(v) == "number") then s = tostring(v) end
            if s ~= "" and s ~= "None" and not string.find(s, "userdata", 1, true) then
                return s
            end
        end
    end
    return ""
end

local function loadOperatingPlanAndFleet()
    if planFleetLoaded then return end
    pcall(function()
        local gs = FindFirstOf("TMLGameState")
        if not gs or not gs:IsValid() then return end

        local op = gs.OperatingPlan
        if op and op:IsValid() then
            -- 1. Alle echten Linien aus OperatingPlan.Lines
            if op.Lines and #cachedPlanLines == 0 then
                local seenL = {}
                op.Lines:ForEach(function(_, elem)
                    pcall(function()
                        local item = elem:get()
                        local ln = readAnyFieldStr(item, {"Name", "LineName", "LineNumber", "Number", "ID", "Ident", "DisplayName"})
                                                if ln ~= "" and not seenL[ln] and #cachedPlanLines < 40 then
                            seenL[ln] = true
                            table.insert(cachedPlanLines, '"' .. escapeJson(ln) .. '"')
                            local dep = readAnyFieldStr(item, {"DepotStopGroup"})
                            if dep ~= "" then
                                table.insert(cachedDepotByLineJson, '"' .. escapeJson(ln) .. '":"' .. escapeJson(dep) .. '"')
                            end
                        end
                    end)
                end)
            end

            -- 2. Alle echten Haltestellen PRO Linie aus OperatingPlan.Routes (86 Routen)
            if op.Routes and #cachedLineStopsJson == 0 then
                local lineBuckets = {}
                local seenAllS = {}
                op.Routes:ForEach(function(_, rEl)
                    pcall(function()
                        local r = rEl:get()
                        if not r or not r:IsValid() then return end
                        local ln = readAnyFieldStr(r, {"line", "Line", "LineNumber"})
                        if ln ~= "" and r.RouteStops then
                            if not lineBuckets[ln] then lineBuckets[ln] = { list = {}, seen = {} } end
                            local b = lineBuckets[ln]
                            r.RouteStops:ForEach(function(_, sEl)
                                pcall(function()
                                    local st = sEl:get()
                                    if not st then return end
                                    local sn = readAnyFieldStr(st, {"StopName", "GroupName"})
                                    local lowSn = sn:lower()
                                    if sn ~= "" and not lowSn:find("abstellplatz", 1, true) and not lowSn:find("depot", 1, true) then
                                        if not b.seen[sn] and #b.list < 65 then
                                            b.seen[sn] = true
                                            table.insert(b.list, '"' .. escapeJson(sn) .. '"')
                                        end
                                        if not seenAllS[sn] and #cachedPlanStopsRaw < 250 then
                                            seenAllS[sn] = true
                                            table.insert(cachedPlanStopsRaw, sn)
                                        end
                                    end
                                end)
                            end)
                        end
                    end)
                end)
                for k, v in pairs(lineBuckets) do
                    if #v.list > 0 then
                        table.insert(cachedLineStopsJson, '"' .. escapeJson(k) .. '":[' .. table.concat(v.list, ",") .. ']')
                    end
                end
            end

            -- 3. Echte Touren-Zuordnungen (Wagen -> Linie) aus OperatingPlan.Tours
            if op.Tours and #cachedTourAssignments == 0 then
                local seenPair = {}
                op.Tours:ForEach(function(_, tEl)
                    pcall(function()
                        local t = tEl:get()
                        if not t then return end
                        local ln = readAnyFieldStr(t, {"line", "Line"})
                        local fw = readAnyFieldStr(t, {"FleetVehicleID"})
                        local d = fw:match("(%d+)")
                        if ln ~= "" and d and #d >= 2 then
                            local pk = d .. "|" .. ln
                            if not seenPair[pk] and #cachedTourAssignments < 250 then
                                seenPair[pk] = true
                                table.insert(cachedTourAssignments, string.format('{"wagon":"%s","line":"%s"}', escapeJson(d), escapeJson(ln)))
                            end
                        end
                    end)
                end)
            end
        end

        -- 4. Alle echten Wagennummern aus VehicleFleet.Vehicles
        local vf = gs.VehicleFleet
        if vf and vf:IsValid() and vf.Vehicles and #cachedFleetWagons == 0 then
            local seenW = {}
            vf.Vehicles:ForEach(function(_, elem)
                pcall(function()
                    local item = elem:get()
                    local raw = readAnyFieldStr(item, {"ID", "iD", "LicensePlate", "LicensePlateString", "VehicleID", "Number", "Name"})
                    local d = raw:match("(%d+)")
                    if d and #d >= 2 and not seenW[d] then
                        seenW[d] = true
                        table.insert(cachedFleetWagonsRaw, d)
                        if #cachedFleetWagons < 180 then
                            table.insert(cachedFleetWagons, '"' .. escapeJson(d) .. '"')
                        end
                    end
                end)
            end)
        end

                -- 0. Betriebshof-Koordinaten ermitteln (PlayerController.DepotLocation -> Fallback DepotStopGroup)
        if not cachedDepotLoc then
            pcall(function()
                local pc = FindFirstOf("PlayerController")
                if pc and pc:IsValid() then
                    local dl = pc["Depot Location"]
                    if dl and (math.abs(dl.X or 0) + math.abs(dl.Y or 0)) > 10 then
                        cachedDepotLoc = { X = dl.X, Y = dl.Y, Z = dl.Z or 0 }
                    end
                end
            end)
        end
        if not cachedDepotLoc and op and op:IsValid() and op.Lines then
            pcall(function()
                op.Lines:ForEach(function(_, elem)
                    pcall(function()
                        local dep = readAnyFieldStr(elem:get(), {"DepotStopGroup"})
                        if dep ~= "" then cachedDepotNames[dep:lower()] = true end
                    end)
                end)
                if next(cachedDepotNames) ~= nil and op.Routes then
                    op.Routes:ForEach(function(_, rEl)
                        if cachedDepotLoc then return end
                        pcall(function()
                            local r = rEl:get()
                            if r and r.RouteStops then
                                r.RouteStops:ForEach(function(_, sEl)
                                    if cachedDepotLoc then return end
                                    pcall(function()
                                        local st = sEl:get()
                                        local sn = readAnyFieldStr(st, {"StopName", "GroupName"}):lower()
                                        if sn ~= "" and cachedDepotNames[sn] and st.WorldPosition then
                                            local wp = st.WorldPosition
                                            if (math.abs(wp.X or 0) + math.abs(wp.Y or 0)) > 10 then
                                                cachedDepotLoc = { X = wp.X, Y = wp.Y, Z = wp.Z or 0 }
                                            end
                                        end
                                    end)
                                end)
                            end
                        end)
                    end)
                end
            end)
        end

        if #cachedPlanLines > 0 and #cachedPlanStopsRaw > 0 and #cachedFleetWagons > 0 then
            planFleetLoaded = true
        end
    end)
end

local function makeWagonNumber(addr)
    local n = tonumber(tostring(addr)) or 0
    if n == 0 then
        local h = 0
        local s = tostring(addr)
        for i = 1, #s do h = (h * 31 + string.byte(s, i)) % 9000 end
        return tostring(1000 + h)
    end
    return tostring(1000 + (math.abs(math.floor(n)) % 8999))
end

local function extractWagonFromBus(bus, fallbackAddr)
    local found = ""
    if bus and bus:IsValid() then
        -- 1. Wenn eigene Flotte aktiv ist -> Fleet Vehicle ID (z.B. 1001)
        pcall(function()
            local useFl = bus["Use Selected Fleet"]
            if useFl == true then
                local fv = bus["Fleet Vehicle"]
                if fv then
                    local id = ""
                    pcall(function() id = fv.ID:ToString() end)
                    if id == "" then pcall(function() id = fv.iD:ToString() end) end
                    if id == "" then pcall(function() id = tostring(fv.ID or "") end) end
                    local d = id:match("(%d+)")
                    if d and #d >= 2 then found = d end
                end
            end
        end)
        -- 2. Exakte Wagennummer aus dem Kennzeichen (z.B. "QV 2578" -> "2578", identisch mit Bus-Innenraum!)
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
        -- 3. Fallback: RandomVehicleID am Bus
        if found == "" then
            pcall(function()
                local rv = bus["RandomVehicleID"]
                if type(rv) == "number" and rv > 0 then found = tostring(math.floor(rv)) end
            end)
        end
    end
    if found == "" then
        if #cachedFleetWagonsRaw >= 8 then
            local h = 0
            local s = tostring(fallbackAddr)
            for i = 1, #s do h = (h * 31 + string.byte(s, i)) % 100000 end
            found = cachedFleetWagonsRaw[(h % #cachedFleetWagonsRaw) + 1]
        else
            found = makeWagonNumber(fallbackAddr)
        end
    end
    return found
end

local function getMyBus()
    local pc = FindFirstOf("PlayerController")
    if pc and pc:IsValid() then
        local okP, pawn = pcall(function() return pc.Pawn end)
        if okP and pawn and pawn:IsValid() then
            local fn = pawn:GetFullName()
            if not string.find(fn, "PlayerCharacter", 1, true) and not string.find(fn, "MenuSelectedVehicle", 1, true) then
                lastBus = pawn
            end
        end
    end
    if lastBus and lastBus:IsValid() then return lastBus end
    return nil
end

local function readLineFromBusLogic(bl)
    local line = ""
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
                        line = s
                        break
                    end
                end
            end
        end
    end)
    if line == "" then
        pcall(function()
            local ti = bl["Bus Trip Info"]
            if ti and ti.RouteIdent then
                for _, k in ipairs({"Line", "LineName", "LineNumber"}) do
                    local okV, v = pcall(function() return ti.RouteIdent[k] end)
                    if okV and v ~= nil then
                        local s = ""
                        pcall(function() s = v:ToString() end)
                        if s == "" then s = tostring(v) end
                        if s ~= "" and s ~= "None" and not string.find(s, "userdata", 1, true) then
                            line = s
                            break
                        end
                    end
                end
            end
        end)
    end
    return line
end

local function updateFunkState()
    if not inWorld then return end
    loadOperatingPlanAndFleet()

    local myBus = getMyBus()
    local myBusAddr = myBus and myBus:GetAddress() or nil
    local myBusLoc = nil
    if myBus and myBus:IsValid() then
        pcall(function() myBusLoc = myBus:K2_GetActorLocation() end)
    end
    local myBusFull = ""
    local myWagon = "4201"
    local speedKmh = 0
    local hazardOn = false
    local accidentsCount = 0
    local propertyDamages = 0
    local extremeBrakes = 0
    local speedingCount = 0
    local speedLimitKmh = 0
    local fuelPct = -1
    local lowEnergy = false
    local isRaining = false
    local isInStop = false
    local autoStopBrake = false
    local doorClearance = false
    local doorAlarm = false
    local airPressureLow = false
    local ignitionOn = true
    local chargerPlugged = false
    local dirtPct = 0
    local inTunnel = false
    local curbstones = 0
    local stopRequested = false
    local wheelchairReq = false
    local stopBrakeBlockers = {}
    local gamePaused = false
    local pedestrianInjureds = 0
    local extremeSteerings = 0
    local safetyBroken = 0
    local offroad = false
    local peopleLeftBehind = 0
    local tempBad = false

    if myBusAddr then
        pcall(function() myBusFull = myBus:GetFName():ToString() end)
        myWagon = extractWagonFromBus(myBus, myBusAddr)

        -- Geschwindigkeit in km/h ueber Standard-UE-Velocity
        pcall(function()
            local vel = myBus:GetVelocity()
            if vel then
                local spd = math.sqrt((vel.X or 0)^2 + (vel.Y or 0)^2 + (vel.Z or 0)^2) * 0.036
                speedKmh = math.floor(spd + 0.5)
            end
        end)

        -- Exakter Warnblinker aus BP_IndicatorModule.WarningLights
        pcall(function()
            local ind = myBus["BP_IndicatorModule"]
            if ind and ind:IsValid() then
                hazardOn = (ind["WarningLights"] == true)
            end
        end)

        -- Exakter Akku / Tank aus BP_EnergyBusModule
        pcall(function()
            local em = myBus["BP_EnergyBusModule"]
            if em and em:IsValid() then
                lowEnergy = (em["LowEnergyWarning"] == true)
                local curE = em["CurrentEnergy"]
                local maxE = em["MaxEnergy"]
                if type(curE) == "number" and type(maxE) == "number" and maxE > 0 then
                    fuelPct = math.min(100, math.max(0, math.floor((curE / maxE) * 100 + 0.5)))
                end
            end
        end)

        -- Unfaelle, Sachschaden, Vollbremsungen, Regen, Haltestellen-Status (verifizierte Properties!)
        pcall(function()
            local v = myBus["Accidents"]
            if type(v) == "number" then accidentsCount = math.floor(v) end
        end)
        pcall(function()
            local v = myBus["Property Damages"]
            if type(v) == "number" then propertyDamages = math.floor(v) end
        end)
        pcall(function()
            local v = myBus["Extreme Brakes"]
            if type(v) == "number" then extremeBrakes = math.floor(v) end
        end)
        -- Echte Tempolimit-Ueberschreitungen & exaktes erlaubtes Tempolimit aus dem Spiel (verifiziert!)
        pcall(function()
            local v = myBus["Radar Control Speedings"]
            if type(v) == "number" and v >= 0 then speedingCount = math.floor(v) end
        end)
        pcall(function()
            local v = myBus["Current Allowed Speed"]
            if type(v) == "number" and v > 0 and v <= 150 then speedLimitKmh = math.floor(v + 0.5) end
        end)
        -- Echter Regen aus Ultra_Dynamic_Weather_C / Ultra_Dynamic_Sky_C (verifiziert!)
        pcall(function()
            if not _G._tbfUdw or not _G._tbfUdw:IsValid() then
                _G._tbfUdw = FindFirstOf("Ultra_Dynamic_Weather_C")
            end
            if _G._tbfUdw and _G._tbfUdw:IsValid() then
                local rds = _G._tbfUdw["Raining Dispatcher State"]
                if type(rds) == "number" and rds >= 1 then isRaining = true end
            end
            if not isRaining then
                if not _G._tbfUds or not _G._tbfUds:IsValid() then
                    _G._tbfUds = FindFirstOf("Ultra_Dynamic_Sky_C")
                end
                if _G._tbfUds and _G._tbfUds:IsValid() then
                    local rv = _G._tbfUds["UDW Rain Value"]
                    if type(rv) == "number" and rv > 0.25 then isRaining = true end
                end
            end
        end)
        pcall(function()
            local v = myBus["RainIntensity"]
            if type(v) == "number" and v > 0.15 then isRaining = true end
        end)
                pcall(function()
            isInStop = (myBus["Is In Stop"] == true)
            autoStopBrake = (myBus["Automatic Stop Brake"] == true)
            doorClearance = (myBus["DoorClearance"] == true)
            doorAlarm = (myBus["Door Alarm Active"] == true)
            airPressureLow = (myBus["AirPressureLow"] == true)
            if type(myBus["Ignition Enabled"]) == "boolean" then ignitionOn = myBus["Ignition Enabled"] end
            chargerPlugged = (myBus["ChargerPlugLeft"] == true) or (myBus["ChargerPlugRight"] == true)
            inTunnel = (myBus["is in Tunnel"] == true)
            stopRequested = (myBus["StopRequested"] == true)
            wheelchairReq = (myBus["WheelchairRequest"] == true)
            local dVal = myBus["Dirt Intensity"]
            if type(dVal) == "number" then dirtPct = math.min(100, math.max(0, math.floor(dVal * 100 + 0.5))) end
            local cb = myBus["Curbstone Collisions"]
            if type(cb) == "number" then curbstones = math.floor(cb) end
        end)
        pcall(function()
            local arr = myBus["Stop Brake Blockers Localize Texts"]
            if arr then
                arr:ForEach(function(_, elem)
                    pcall(function()
                        local txt = elem:get():ToString()
                        if txt and txt ~= "" and txt ~= "None" and #stopBrakeBlockers < 6 then
                            table.insert(stopBrakeBlockers, '"' .. escapeJson(txt) .. '"')
                        end
                    end)
                end)
            end
        end)
    end

    -- 1. Map / Stadtname
            pcall(function()
            local pc = FindFirstOf("PlayerController")
            if pc and pc:IsValid() then
                gamePaused = (pc["Pause Game"] == true) or (pc["Client Game Paused"] == true)
            end
        end)
        pcall(function()
            local v = myBus["Pedestrian Injureds"]
            if type(v) == "number" then pedestrianInjureds = math.floor(v) end
        end)
        pcall(function()
            local v = myBus["Extreme Steerings"]
            if type(v) == "number" then extremeSteerings = math.floor(v) end
        end)
        pcall(function()
            local v = myBus["Safety distance broken"]
            if type(v) == "number" then safetyBroken = math.floor(v) end
        end)
        pcall(function()
            offroad = (myBus["Currently Offroad"] == true)
        end)
        pcall(function()
            local pm = myBus["BP_PassengerModule"]
            if pm and pm:IsValid() then
                local lb = pm["Number of People Left Behind"]
                if type(lb) == "number" then peopleLeftBehind = math.floor(lb) end
            end
        end)
        pcall(function()
            local ag = myBus["BP_AggroMode"]
            if ag and ag:IsValid() then
                local tc = ag["Temperature Comment Intervale"]
                if type(tc) == "number" and tc > 0 then tempBad = true end
            end
        end)
    local mapName = ""
    pcall(function()
        local gs = FindFirstOf("TMLGameState")
        if gs and gs:IsValid() then
            local op = gs.OperatingPlan
            if op and op:IsValid() then
                local amn = op.AssignedMapName
                if amn then
                    local s = ""
                    pcall(function() s = amn:ToString() end)
                    if s == "" and type(amn) == "string" then s = amn end
                    if s ~= "" and s ~= "None" then mapName = s end
                end
            end
        end
    end)
    if mapName == "" and myBus and myBus:IsValid() then
        pcall(function()
            local fn = myBus:GetFullName()
            local m = fn:match("/Maps/([^/%.]+)")
            if m and m ~= "" then mapName = m end
        end)
    end

    -- 2. Alle geladenen Haltestellennamen der Map + Distanz zur naechsten Haltestelle + Positionen
    local mapStops = {}
    local seenStops = {}
    local stopLocByName = {}
    local nearestStopM = 9999
    local stops = FindAllOf("BP_BusStop_C")
    if stops then
        for _, s in ipairs(stops) do
            if s and s:IsValid() then
                local okN, n = pcall(function() return s["Stop Name"]:ToString() end)
                local okD, d = pcall(function() return s["Distance To Player"] end)
                if okD and type(d) == "number" and d >= 0 then
                    local dm = math.floor(d / 100.0 + 0.5)
                    if dm < nearestStopM then nearestStopM = dm end
                end
                if okN and n and n ~= "" and n ~= "None" then
                    local lowN = n:lower()
                    if not stopLocByName[n] and not lowN:find("abstellplatz", 1, true) and not lowN:find("depot", 1, true) then
                        local okL, loc = pcall(function() return s:K2_GetActorLocation() end)
                        if okL and loc then stopLocByName[n] = loc end
                    end
                    if not seenStops[n] and #mapStops < 120 then
                        seenStops[n] = true
                        table.insert(mapStops, '"' .. escapeJson(n) .. '"')
                    end
                end
            end
        end
    end

    for _, ps in ipairs(cachedPlanStopsRaw) do
        if not seenStops[ps] and #mapStops < 260 then
            seenStops[ps] = true
            table.insert(mapStops, '"' .. escapeJson(ps) .. '"')
        end
    end

        -- Fallback-Suche fuer Betriebshof in geladenen Haltestellen
    if not cachedDepotLoc then
        for sName, sloc in pairs(stopLocByName) do
            local ln = sName:lower()
            if ln:find("betriebshof", 1, true) or ln:find("depot", 1, true) or ln:find("abstellplatz", 1, true) or cachedDepotNames[ln] then
                cachedDepotLoc = { X = sloc.X or 0, Y = sloc.Y or 0, Z = sloc.Z or 0 }
                break
            end
        end
    end
    local depotDistM = -1
    if cachedDepotLoc and myBusLoc then
        local dx = (myBusLoc.X or 0) - (cachedDepotLoc.X or 0)
        local dy = (myBusLoc.Y or 0) - (cachedDepotLoc.Y or 0)
        depotDistM = math.floor(math.sqrt(dx * dx + dy * dy) / 100.0 + 0.5)
    end

    -- 3. Eigene BusLogic + alle anderen echten KI-Busse auf der Map!
    local myLine = ""
    local curStop = ""
    local nextStop = ""
    local endStop = ""
    local routeStops = {}
    local tourActive = false
    local tourFinished = false
    local aiBuses = {}

    local seenAiAddr = {}
    local aiBusMap = {}
    local aiBusOrder = {}
    local function addAiBus(busObj, bLine, bCurStop, bEndStop)
        if not busObj or not busObj:IsValid() then return end
        local addr = busObj:GetAddress()
        if addr == myBusAddr or seenAiAddr[addr] or #aiBusOrder >= 40 then return end
        local fn = ""
        pcall(function() fn = busObj:GetFullName() end)
        if string.find(fn, "MenuSelectedVehicle", 1, true) then return end
        seenAiAddr[addr] = true

        local aiWagon = extractWagonFromBus(busObj, addr)
        if aiWagon == myWagon then return end

        if bLine == "" then
            pcall(function()
                local blComp = busObj["BusLogic"] or busObj["BP_TheBus_BusLogic"]
                if blComp and blComp:IsValid() then bLine = readLineFromBusLogic(blComp) end
            end)
        end
        if bLine == "" then
            bLine = readAnyFieldStr(busObj, {"Line", "LineName", "LineNumber", "RouteLine", "DisplayLine"})
        end
        if bEndStop == "" then
            bEndStop = readAnyFieldStr(busObj, {"Destination", "TargetStop", "EndStop", "DisplayDestination"})
        end

        local aiSpeedKmh = -1
        pcall(function()
            local vel = busObj:GetVelocity()
            if vel then
                local spd = math.sqrt((vel.X or 0)^2 + (vel.Y or 0)^2 + (vel.Z or 0)^2) * 0.036
                aiSpeedKmh = math.floor(spd + 0.5)
            end
        end)

        local distM = -1
        local bloc = nil
        pcall(function() bloc = busObj:K2_GetActorLocation() end)
        if bloc and myBusLoc then
            local dx = (bloc.X or 0) - (myBusLoc.X or 0)
            local dy = (bloc.Y or 0) - (myBusLoc.Y or 0)
            distM = math.floor(math.sqrt(dx * dx + dy * dy) / 100.0 + 0.5)
        end
        if bCurStop == "" and bloc then
            local bestD = 999999999
            for sName, sloc in pairs(stopLocByName) do
                local dx = (bloc.X or 0) - (sloc.X or 0)
                local dy = (bloc.Y or 0) - (sloc.Y or 0)
                local d2 = dx * dx + dy * dy
                if d2 < bestD then bestD = d2; bCurStop = sName end
            end
        end

        -- Falls ein echter Bus + sein Proxy dieselbe Wagennummer haben: reichhaltigeren Eintrag behalten!
        local existing = aiBusMap[aiWagon]
        if existing then
            if existing.line == "" and bLine ~= "" then existing.line = bLine end
            if existing.curStop == "" and bCurStop ~= "" then existing.curStop = bCurStop end
            if existing.endStop == "" and bEndStop ~= "" then existing.endStop = bEndStop end
            if existing.speedKmh < 0 and aiSpeedKmh >= 0 then existing.speedKmh = aiSpeedKmh end
            if (existing.distM < 0) or (distM >= 0 and distM < existing.distM) then existing.distM = distM end
            return
        end

        local entry = {
            wagon = aiWagon,
            line = bLine,
            curStop = bCurStop,
            endStop = bEndStop,
            distM = distM,
            speedKmh = aiSpeedKmh
        }
        aiBusMap[aiWagon] = entry
        table.insert(aiBusOrder, aiWagon)
    end

    local bls = FindAllOf("BP_TheBus_BusLogic_C")
    if bls then
        for _, bl in ipairs(bls) do
            if bl and bl:IsValid() then
                local okO, outer = pcall(function() return bl:GetOuter() end)
                local isMine = (myBusAddr ~= nil and okO and outer and outer:IsValid() and outer:GetAddress() == myBusAddr)
                if not isMine and myBusFull ~= "" then
                    local okFn, fn = pcall(function() return bl:GetFullName() end)
                    isMine = (okFn and fn and string.find(fn, myBusFull, 1, true) ~= nil)
                end
                local bLine = readLineFromBusLogic(bl)
                local bCurStop, bNextStop, bEndStop = "", "", ""
                local bStopList = {}
                local bFinished = false
                local bHasTour = false

                pcall(function()
                    local ti = bl["Bus Trip Info"]
                    if ti and ti.Stops then
                        local num = 0
                        pcall(function() num = ti.Stops:GetArrayNum() end)
                        if num > 0 then
                            bHasTour = true
                            local ci = 0
                            pcall(function() ci = ti.CurrentStopIndex or 0 end)
                            pcall(function() bFinished = (ti.Finished == true) end)
                            local listNames = {}
                            ti.Stops:ForEach(function(_, elem)
                                local item = elem:get()
                                if item and item.RouteStopInfo then
                                    local sn = ""
                                    pcall(function() sn = item.RouteStopInfo.StopName:ToString() end)
                                    table.insert(listNames, sn)
                                end
                            end)
                            if #listNames > 0 then
                                local idx1 = math.max(1, math.min(#listNames, ci + 1))
                                bCurStop = listNames[idx1] or ""
                                bNextStop = listNames[math.min(#listNames, idx1 + 1)] or ""
                                bEndStop = listNames[#listNames] or ""
                                for k = idx1, #listNames do
                                    if listNames[k] and listNames[k] ~= "" then
                                        table.insert(bStopList, '"' .. escapeJson(listNames[k]) .. '"')
                                    end
                                end
                            end
                        end
                    end
                end)

                if isMine then
                    myLine = bLine
                    curStop = bCurStop
                    nextStop = bNextStop
                    endStop = bEndStop
                    routeStops = bStopList
                    tourActive = bHasTour
                    tourFinished = bFinished
                elseif okO and outer and outer:IsValid() then
                    addAiBus(outer, bLine, bCurStop, bEndStop)
                end
            end
        end
    end

    -- Alle weiteren KI-Busse aus TMLGameState.Vehicles Driving Tour & BP_BusBase_C (wie blaue Pfeile auf der Minimap!)
    pcall(function()
        local gs = FindFirstOf("TMLGameState")
        if gs and gs:IsValid() then
            for _, field in ipairs({"Vehicles Driving Tour", "Vehicles"}) do
                local arr = gs[field]
                if arr then
                    arr:ForEach(function(_, elem)
                        pcall(function() addAiBus(elem:get(), "", "", "") end)
                    end)
                end
            end
        end
    end)
    pcall(function()
        local allBuses = FindAllOf("BP_BusBase_C")
        if allBuses then
            for _, b in ipairs(allBuses) do
                addAiBus(b, "", "", "")
            end
        end
    end)
    -- Echte KI-Bus-Proxies ueber schnelle Hash-Lookup-Klassen (NIE FindAllOf("Actor") -> 0 Ruckler!)
    local proxyClasses = {
        "BP_Ebusco_2_2_12m2D_Proxy_C",
        "BP_Ebusco_2_2_12m3D_Proxy_C",
        "BP_Ebusco_2_2_18m3D_Proxy_C",
        "BP_MAN_LionsCity_Proxy_C",
        "BP_MAN_LionsCity_DD_Proxy_C",
        "BP_Solaris_Urbino_12_Proxy_C",
        "BP_Solaris_Urbino_18_Proxy_C",
        "BP_Scania_Citywide_12M_Proxy_C",
        "BP_Scania_Citywide_18M_Proxy_C",
        "BP_VDL_Citea_Proxy_C",
        "BP_Galaxis_Proxy_C"
    }
    tickCounter = tickCounter + 1
    if tickCounter == 1 or (tickCounter % 4 == 0) then
        cachedProxyBuses = {}
        for _, pCls in ipairs(proxyClasses) do
            pcall(function()
                local list = FindAllOf(pCls)
                if list then
                    for _, a in ipairs(list) do
                        if a and a:IsValid() then
                            table.insert(cachedProxyBuses, a)
                        end
                    end
                end
            end)
        end
    end
    for _, p in ipairs(cachedProxyBuses) do
        if p and p:IsValid() then
            addAiBus(p, "", "", "")
        end
    end
    for _, wKey in ipairs(aiBusOrder) do
        local e = aiBusMap[wKey]
        if e then
            table.insert(aiBuses, string.format(
                '{"wagon":"%s","line":"%s","curStop":"%s","endStop":"%s","distM":%d,"speedKmh":%d}',
                escapeJson(e.wagon),
                escapeJson(e.line),
                escapeJson(e.curStop),
                escapeJson(e.endStop),
                e.distM,
                e.speedKmh
            ))
        end
    end

    -- 4. Uhrzeit, Datum & Abweichung aus dem eigenen Atron (mit Fallback auf erstes Atron)
    local atronTime = ""
    local atronDate = ""
    local atronOffset = ""
    local atrons = FindAllOf("UMG_TB_NAtron_Main_C")
    if atrons then
        local chosenAtron = nil
        for _, cand in ipairs(atrons) do
            if cand and cand:IsValid() then
                local okFn, fn = pcall(function() return cand:GetFullName() end)
                if myBusFull ~= "" and okFn and fn and string.find(fn, myBusFull, 1, true) then
                    chosenAtron = cand
                    break
                end
                if not chosenAtron then chosenAtron = cand end
            end
        end
        if chosenAtron and chosenAtron:IsValid() then
            pcall(function()
                local ti = chosenAtron["UMG_TB_NAtron_Time_Icons"]
                if ti and ti:IsValid() then
                    pcall(function() atronTime = ti.TextTime:GetText():ToString() end)
                    pcall(function() atronOffset = ti.TextTimeOffset:GetText():ToString() end)
                    pcall(function() atronDate = ti.TextDate:GetText():ToString() end)
                end
            end)
        end
    end

    -- 5. Fahrgastzahl im eigenen Bus + EXAKT wartende Fahrgaeste fuer DEINEN Bus an der naechsten Haltestelle (wie BusStopRadar!)
    local onboard = 0
    local nextStopWaiting = 0
    local nextLoc = (nextStop ~= "" and stopLocByName[nextStop]) or nil
    if myBusAddr then
        local npcs = FindAllOf("BP_ModularCharacterNPC_C")
        if npcs then
            for _, npc in ipairs(npcs) do
                if npc and npc:IsValid() then
                    local okAtt, parent = pcall(function() return npc:GetAttachParentActor() end)
                    local isAttachedToBus = okAtt and parent and parent:IsValid()
                    if isAttachedToBus then
                        if parent:GetAddress() == myBusAddr then
                            onboard = onboard + 1
                        end
                    elseif nextLoc then
                        -- Exakte BusStopRadar-Pruefung: wartet wirklich auf DEINEN Bus & ist noch nicht eingestiegen!
                        local okBus, busObj = pcall(function() return npc["Bus to Take"] end)
                        local isMyBus = okBus and busObj and busObj:IsValid() and (busObj:GetAddress() == myBusAddr)
                        if isMyBus then
                            local okEnter, shouldEnter = pcall(function() return npc["Should Enter"] end)
                            local okSeat, seatIdx = pcall(function() return npc["Seat Index"] end)
                            local busEntered = false
                            pcall(function()
                                local pdo = npc["PassengerDataObj"]
                                if pdo and pdo:IsValid() and pdo["Bus Entered"] == true then busEntered = true end
                            end)
                            if (okEnter and shouldEnter == true) and (not busEntered) and (not okSeat or type(seatIdx) ~= "number" or seatIdx < 0) then
                                local okL, nloc = pcall(function() return npc:K2_GetActorLocation() end)
                                if okL and nloc then
                                    local dx = (nloc.X or 0) - (nextLoc.X or 0)
                                    local dy = (nloc.Y or 0) - (nextLoc.Y or 0)
                                    if (dx * dx + dy * dy) <= (2500 * 2500) then
                                        nextStopWaiting = nextStopWaiting + 1
                                    end
                                end
                            end
                        end
                    end
                end
            end
        end
    end

    -- 6. Echte Live-Events (Feuer, Polizei, Baustelle, Unfall, Blitzer) aus GameEventManager & TMLGameState
    local liveEvents = {}
    local seenEvt = {}
    local function addEventObj(obj)
        if not obj or not obj:IsValid() then return end
        local fn = ""
        pcall(function() fn = obj:GetFullName() end)
        if fn == "" or seenEvt[fn] then return end
        seenEvt[fn] = true
        local cls = ""
        pcall(function() cls = obj:GetClass():GetFName():ToString() end)
        local cl = (cls .. " " .. fn):lower()
        -- Interne Bus-Defekte (WC/WLAN) sind keine Strassen-Einsaetze -> ignorieren!
        if cl:find("wcdefect", 1, true) or cl:find("wlandefect", 1, true) then return end
        local evType = "einsatz"
        if cl:find("fire", 1, true) or cl:find("feuer", 1, true) or cl:find("brand", 1, true) then evType = "feuer"
        elseif cl:find("radar", 1, true) or cl:find("blitzer", 1, true) or cl:find("speed", 1, true) then evType = "blitzer"
        elseif cl:find("police", 1, true) or cl:find("polizei", 1, true) or cl:find("control", 1, true) then evType = "polizei"
        elseif cl:find("construct", 1, true) or cl:find("baustell", 1, true) or cl:find("roadwork", 1, true) then evType = "baustelle"
        elseif cl:find("accident", 1, true) or cl:find("crash", 1, true) or cl:find("unfall", 1, true) then evType = "unfall"
        elseif cl:find("ambul", 1, true) or cl:find("rettung", 1, true) or cl:find("medic", 1, true) then evType = "rettung"
        end
        local nearStop = ""
        pcall(function()
            local eloc = obj:K2_GetActorLocation()
            if eloc then
                local bestD = 999999999
                for sName, sloc in pairs(stopLocByName) do
                    local dx = (eloc.X or 0) - (sloc.X or 0)
                    local dy = (eloc.Y or 0) - (sloc.Y or 0)
                    local d2 = dx * dx + dy * dy
                    if d2 < bestD then bestD = d2; nearStop = sName end
                end
            end
        end)
        table.insert(liveEvents, string.format(
            '{"id":"%s","type":"%s","stop":"%s"}',
            escapeJson(fn), escapeJson(evType), escapeJson(nearStop)
        ))
    end

    pcall(function()
        local gem = FindFirstOf("BP_TheBus_GameEventManager_C")
        if gem and gem:IsValid() then
            local arr = gem["Game Events"]
            if arr then
                arr:ForEach(function(_, elem)
                    pcall(function() addEventObj(elem:get()) end)
                end)
            end
        end
    end)
    pcall(function()
        local gs = FindFirstOf("TMLGameState")
        if gs and gs:IsValid() then
            local arr = gs["ActiveLiveEvents"]
            if arr then
                arr:ForEach(function(_, elem)
                    pcall(function() addEventObj(elem:get()) end)
                end)
            end
        end
    end)

    local f = io.open(stateFile, "w")
    if f then
        f:write(string.format(
            '{"inWorld":true,"map":"%s","depotDistM":%d,"wagon":"%s","line":"%s","time":"%s","date":"%s","offset":"%s","curStop":"%s","nextStop":"%s","endStop":"%s","tourActive":%s,"finished":%s,"onboard":%d,"speedKmh":%d,"nearestStopM":%d,"nextStopWaiting":%d,"isInStop":%s,"hazard":%s,"accidents":%d,"propertyDamages":%d,"extremeBrakes":%d,"speeding":%d,"speedLimit":%d,"fuelPct":%d,"lowEnergy":%s,"rain":%s,"liveEvents":[%s],"routeStops":[%s],"mapStops":[%s],"planLines":[%s],"fleetWagons":[%s],"aiBuses":[%s],"lineStops":{%s},"tourAssignments":[%s],"autoStopBrake":%s,"doorClearance":%s,"doorAlarm":%s,"airPressureLow":%s,"ignition":%s,"chargerPlugged":%s,"dirtPct":%d,"inTunnel":%s,"curbstones":%d,"stopRequested":%s,"wheelchairReq":%s,"stopBrakeBlockers":[%s],"gamePaused":%s,"pedestrianInjureds":%d,"extremeSteerings":%d,"safetyBroken":%d,"offroad":%s,"peopleLeftBehind":%d,"tempBad":%s,"depotByLine":{%s}}',
            escapeJson(mapName),
            depotDistM,
            escapeJson(myWagon),
            escapeJson(myLine),
            escapeJson(atronTime),
            escapeJson(atronDate),
            escapeJson(atronOffset),
            escapeJson(curStop),
            escapeJson(nextStop),
            escapeJson(endStop),
            tostring(tourActive),
            tostring(tourFinished),
            onboard,
            speedKmh,
            nearestStopM,
            nextStopWaiting,
            tostring(isInStop),
            tostring(hazardOn),
            accidentsCount,
            propertyDamages,
            extremeBrakes,
            speedingCount,
            speedLimitKmh,
            fuelPct,
            tostring(lowEnergy),
            tostring(isRaining),
            table.concat(liveEvents, ","),
            table.concat(routeStops, ","),
            table.concat(mapStops, ","),
            table.concat(cachedPlanLines, ","),
            table.concat(cachedFleetWagons, ","),
            table.concat(aiBuses, ","),
            table.concat(cachedLineStopsJson, ","),
            table.concat(cachedTourAssignments, ","),
            tostring(autoStopBrake),
            tostring(doorClearance),
            tostring(doorAlarm),
            tostring(airPressureLow),
            tostring(ignitionOn),
            tostring(chargerPlugged),
            dirtPct,
            tostring(inTunnel),
            curbstones,
            tostring(stopRequested),
            tostring(wheelchairReq),
            table.concat(stopBrakeBlockers, ","),
            tostring(gamePaused),
            pedestrianInjureds,
            extremeSteerings,
            safetyBroken,
            tostring(offroad),
            peopleLeftBehind,
            tostring(tempBad),
            table.concat(cachedDepotByLineJson, ",")
        ))
        f:close()
    end
end

RegisterHook("/Script/Engine.PlayerController:ClientRestart", function(Context)
    inWorld = true
end)

LoopAsync(1200, function()
    if not inFunkTick then
        inFunkTick = true
        ExecuteInGameThread(function()
            if not inWorld then
                if getMyBus() ~= nil then inWorld = true end
            end
            if inWorld then
                pcall(updateFunkState)
            end
            inFunkTick = false
        end)
    end
    return false
end)

local f = io.open(stateFile, "w")
if f then
    f:write('{"inWorld":false,"map":"","wagon":"","line":"","time":"","offset":"","curStop":"","nextStop":"","endStop":"","tourActive":false,"finished":false,"onboard":0,"mapStops":[],"aiBuses":[]}')
    f:close()
end

os.execute('start "" "' .. modDir .. '\\Menu\\TheBusFunk.exe" -AutoStarted')
print("[TheBusFunk] Mod loaded.\n")