-- TheBusTwitch UE4SS Mod
-- Assigns Twitch viewers to ALL nearby BP_ModularCharacterNPC_C (passengers + pedestrians)
-- and renders 3D TextRenderComponent nametags without spoiling who boards.

local modDir = debug.getinfo(1, "S").source:match("^@?(.*)[\\/]Scripts[\\/]")
local ipcDir = modDir .. "\\ipc"
os.execute('mkdir "' .. ipcDir .. '" 2>nul')

local queueFile  = ipcDir .. "\\viewer_queue.json"
local statusFile = ipcDir .. "\\crowd_status.json"

local ASSIGN_MAX_DIST_CM   = 12000.0
local RELEASE_DIST_CM      = 15000.0
local NAMETAG_SHOW_DIST_CM = 5500.0

local inWorld = false
local lastBus = nil
local viewerPool = {}
local lastSeenMsgId = {}
local assignedNpcs = {}
local showNametags = true
local onlyCommandJoin = false
local lastCrowdDbg = ""
local completedRideCount = {}
local trackedUser = ""
local loggedRotErr = false
local tickCounter = 0
local inTick = false

local function escapeJson(s)
    if s == nil then return "" end
    s = tostring(s)
    s = s:gsub("\\", "\\\\"):gsub('"', '\\"'):gsub("\n", " "):gsub("\r", "")
    return s
end

local function readFileAll(path)
    local f = io.open(path, "r")
    if not f then return nil end
    local c = f:read("*a")
    f:close()
    return c
end

local function codepointToUtf8(cp)
    if cp < 0x80 then
        return string.char(cp)
    elseif cp < 0x800 then
        return string.char(0xC0 + math.floor(cp / 64), 0x80 + (cp % 64))
    elseif cp < 0x10000 then
        return string.char(0xE0 + math.floor(cp / 4096), 0x80 + (math.floor(cp / 64) % 64), 0x80 + (cp % 64))
    else
        return string.char(0xF0 + math.floor(cp / 262144), 0x80 + (math.floor(cp / 4096) % 64), 0x80 + (math.floor(cp / 64) % 64), 0x80 + (cp % 64))
    end
end

local decodeJsonValue

local function skipWs(s, i)
    local _, e = s:find("^[ \t\r\n]+", i)
    return e and (e + 1) or i
end

local function parseJsonString(s, i)
    i = i + 1
    local out = {}
    local len = #s
    while i <= len do
        local c = s:sub(i, i)
        if c == '"' then
            return table.concat(out), i + 1
        elseif c == "\\" then
            local nxt = s:sub(i + 1, i + 1)
            if nxt == '"' or nxt == "\\" or nxt == "/" then
                table.insert(out, nxt); i = i + 2
            elseif nxt == "b" then table.insert(out, "\b"); i = i + 2
            elseif nxt == "f" then table.insert(out, "\f"); i = i + 2
            elseif nxt == "n" then table.insert(out, "\n"); i = i + 2
            elseif nxt == "r" then table.insert(out, "\r"); i = i + 2
            elseif nxt == "t" then table.insert(out, "\t"); i = i + 2
            elseif nxt == "u" then
                local hex = s:sub(i + 2, i + 5)
                local cp = tonumber(hex, 16)
                if cp then
                    if cp >= 0xD800 and cp <= 0xDBFF and s:sub(i + 6, i + 7) == "\\u" then
                        local hex2 = s:sub(i + 8, i + 11)
                        local cp2 = tonumber(hex2, 16)
                        if cp2 and cp2 >= 0xDC00 and cp2 <= 0xDFFF then
                            cp = 0x10000 + (cp - 0xD800) * 0x400 + (cp2 - 0xDC00)
                            i = i + 12
                        else
                            i = i + 6
                        end
                    else
                        i = i + 6
                    end
                    table.insert(out, codepointToUtf8(cp))
                else
                    i = i + 2
                end
            else
                table.insert(out, nxt); i = i + 2
            end
        else
            local nextSpecial = s:find('["\\]', i)
            if not nextSpecial then error("Unterminated string") end
            if nextSpecial > i then
                table.insert(out, s:sub(i, nextSpecial - 1))
                i = nextSpecial
            else
                table.insert(out, c)
                i = i + 1
            end
        end
    end
    error("Unterminated string")
end

local function parseJsonArray(s, i)
    i = skipWs(s, i + 1)
    local arr = {}
    if s:sub(i, i) == "]" then return arr, i + 1 end
    while i <= #s do
        local val
        val, i = decodeJsonValue(s, i)
        table.insert(arr, val)
        i = skipWs(s, i)
        local c = s:sub(i, i)
        if c == "]" then return arr, i + 1 end
        if c ~= "," then error("Expected , or ]") end
        i = skipWs(s, i + 1)
    end
    error("Unterminated array")
end

local function parseJsonObject(s, i)
    i = skipWs(s, i + 1)
    local obj = {}
    if s:sub(i, i) == "}" then return obj, i + 1 end
    while i <= #s do
        if s:sub(i, i) ~= '"' then error("Expected key") end
        local key, val
        key, i = parseJsonString(s, i)
        i = skipWs(s, i)
        if s:sub(i, i) ~= ":" then error("Expected :") end
        i = skipWs(s, i + 1)
        val, i = decodeJsonValue(s, i)
        obj[key] = val
        i = skipWs(s, i)
        local c = s:sub(i, i)
        if c == "}" then return obj, i + 1 end
        if c ~= "," then error("Expected , or }") end
        i = skipWs(s, i + 1)
    end
    error("Unterminated object")
end

decodeJsonValue = function(s, i)
    i = skipWs(s, i)
    local c = s:sub(i, i)
    if c == "{" then return parseJsonObject(s, i)
    elseif c == "[" then return parseJsonArray(s, i)
    elseif c == '"' then return parseJsonString(s, i)
    elseif s:sub(i, i + 3) == "true" then return true, i + 4
    elseif s:sub(i, i + 4) == "false" then return false, i + 5
    elseif s:sub(i, i + 3) == "null" then return nil, i + 4
    else
        local numStr = s:match("^-?%d+%.?%d*[eE]?[+-]?%d*", i)
        if not numStr or numStr == "" then error("Invalid JSON token at " .. i) end
        return tonumber(numStr), i + #numStr
    end
end

local function decodeJson(raw)
    if not raw or raw == "" then return nil end
    if raw:sub(1, 3) == "\239\187\191" then raw = raw:sub(4) end
    local ok, res = pcall(decodeJsonValue, raw, 1)
    if ok then return res end
    return nil
end

local function wrapBubbleText(msg, maxCols)
    if not msg or msg == "" then return "" end
    maxCols = maxCols or 30
    local lines = {}
    local cur = ""
    for word in msg:gmatch("%S+") do
        if #word > maxCols then
            if cur ~= "" then table.insert(lines, cur); cur = "" end
            while #word > maxCols and #lines < 4 do
                table.insert(lines, word:sub(1, maxCols))
                word = word:sub(maxCols + 1)
            end
            cur = word
        elseif cur == "" then
            cur = word
        elseif (#cur + 1 + #word) <= maxCols then
            cur = cur .. " " .. word
        else
            table.insert(lines, cur)
            cur = word
        end
        if #lines >= 4 then break end
    end
    if cur ~= "" and #lines < 4 then table.insert(lines, cur) end
    if #lines == 0 then return "" end
    return '"' .. table.concat(lines, "\n") .. '"'
end

local function loadViewerPool()
    local raw = readFileAll(queueFile)
    if not raw or raw == "" then return end

    local data = decodeJson(raw)
    if type(data) ~= "table" then return end

    if type(data.showNametags) == "boolean" then showNametags = data.showNametags end
    if type(data.onlyCommandJoin) == "boolean" then onlyCommandJoin = data.onlyCommandJoin end
    if type(data.trackedUser) == "string" then
        trackedUser = data.trackedUser
    end

    if type(data.viewers) == "table" then
        local list = {}
        for _, v in ipairs(data.viewers) do
            if type(v) == "table" and type(v.name) == "string" and v.name ~= "" then
                local name      = v.name
                local role      = (type(v.role) == "string" and v.role ~= "") and v.role or "VIEWER"
                local subMonths = tonumber(v.subMonths) or 0
                local partner   = (v.partner == true)
                local colorHex  = type(v.color) == "string" and v.color or ""
                local msg       = type(v.msg) == "string" and v.msg or ""
                                local msgId       = tonumber(v.msgId) or 0
                local wantsRide   = (v.wantsRide == true)

                table.insert(list, {
                    name = name, role = role, subMonths = subMonths,
                    partner = partner, color = colorHex, msg = msg, msgId = msgId,
                    wantsRide = wantsRide
                })


                if msg ~= "" and msgId > (lastSeenMsgId[name] or 0) then
                    lastSeenMsgId[name] = msgId
                    for _, info in pairs(assignedNpcs) do
                        if info.name == name then
                            info.bubbleText = msg
                            info.bubbleUntil = os.clock() + 12.0
                            info.lastTrkLabel = nil
                            if info.tagComp and info.tagComp:IsValid() then
                                pcall(function()
                                    info.tagComp:K2_SetText(FText(info.baseLabel .. "\n" .. wrapBubbleText(msg, 30)))
                                end)
                            end
                        end
                    end
                end
            end
        end
        if #list ~= #viewerPool then
            print(string.format("[TheBusTwitch] Viewer pool updated: %d viewers\n", #list))
        end
        viewerPool = list
    end
end

local loggedBadPawn = false
local function getMyBus()
    local pcs = FindAllOf("PlayerController")
    if pcs then
        for _, pc in ipairs(pcs) do
            if pc and pc:IsValid() then
                local okP, pawn = pcall(function() return pc.Pawn end)
                if okP and pawn and pawn:IsValid() then
                    local fn = pawn:GetFullName()
                    if not string.find(fn, "PlayerCharacter", 1, true)
                       and not string.find(fn, "SpectatorPawn", 1, true)
                       and not string.find(fn, "DefaultPawn", 1, true)
                       and not string.find(fn, "MenuSelectedVehicle", 1, true) then
                        lastBus = pawn
                        loggedBadPawn = false
                        break
                    elseif not loggedBadPawn then
                        loggedBadPawn = true
                        print("[TheBusTwitch] Hinweis: Pawn ist " .. tostring(fn) .. "\n")
                    end
                end
            end
        end
    end
    if lastBus and lastBus:IsValid() then return lastBus end
    lastBus = nil
    return nil
end

local function getCameraLocation()
    local camLoc = nil
    pcall(function()
        local pc = FindFirstOf("PlayerController")
        if pc and pc:IsValid() and pc.PlayerCameraManager and pc.PlayerCameraManager:IsValid() then
            camLoc = pc.PlayerCameraManager:GetCameraLocation()
        end
    end)
    return camLoc
end

local function getDistSq(locA, locB)
    if not locA or not locB then return 0.0 end
    local dx = locA.X - locB.X
    local dy = locA.Y - locB.Y
    local dz = locA.Z - locB.Z
    return dx * dx + dy * dy + dz * dz
end

local function parseHexColor(hex)
    if type(hex) ~= "string" then return nil end
    local r, g, b = hex:match("^#(%x%x)(%x%x)(%x%x)$")
    if r and g and b then
        return { R = tonumber(r, 16), G = tonumber(g, 16), B = tonumber(b, 16), A = 255 }
    end
    return nil
end

local function getRoleColor(role, colorHex)
    if role == "MOD" then return { R = 0, G = 255, B = 127, A = 255 }
    elseif role == "VIP" then return { R = 255, G = 105, B = 180, A = 255 }
    elseif role == "FOUNDER" or role == "SUB" then return { R = 255, G = 215, B = 0, A = 255 }
    else
        local parsed = parseHexColor(colorHex)
        if parsed then return parsed end
    end
    return { R = 255, G = 255, B = 255, A = 255 }
end

local function attachNametag(npc, displayText, role, colorHex)
    if not showNametags then return nil end
    local ok, comp = pcall(function()
        local tcClass = StaticFindObject("/Script/Engine.TextRenderComponent")
        if not tcClass or not tcClass:IsValid() then
            error("TextRenderComponent class not found")
        end

        local tr = nil
        local okExisting, existingList = pcall(function() return npc:K2_GetComponentsByClass(tcClass) end)
        if okExisting and existingList then
            pcall(function()
                existingList:ForEach(function(idx, elem)
                    local c = elem:get()
                    if c and c:IsValid() and not tr then
                        tr = c
                    end
                end)
            end)
        end

        if not tr or not tr:IsValid() then
            tr = npc:AddComponentByClass(
                tcClass,
                false,
                {
                    Rotation = { X = 0.0, Y = 0.0, Z = 0.0, W = 1.0 },
                    Translation = { X = 0.0, Y = 0.0, Z = 105.0 },
                    Scale3D = { X = 1.0, Y = 1.0, Z = 1.0 }
                },
                false
            )
        end
        if not tr or not tr:IsValid() then
            error("AddComponentByClass failed")
        end
        tr:SetHorizontalAlignment(1)
        pcall(function() tr:SetVerticalAlignment(2) end)
        tr:SetWorldSize(6.5)
        pcall(function() tr:SetCastShadow(false) end)
        pcall(function() tr:SetTextRenderColor(getRoleColor(role, colorHex)) end)
        tr:K2_SetText(FText(displayText))
        return tr
    end)
    if not ok then
        print("[TheBusTwitch] attachNametag ERROR: " .. tostring(comp) .. "\n")
        return nil
    end
    if comp and comp:IsValid() then
        return comp
    end
    return nil
end

local function destroyNpcExtras(info)
    if not info then return end
    if info.tagComp and info.tagComp:IsValid() then
        pcall(function() info.tagComp:K2_DestroyComponent(info.tagComp) end)
    end
    if info.trackLight and info.trackLight:IsValid() then
        pcall(function() info.trackLight:K2_DestroyComponent(info.trackLight) end)
    end
end

local function pickUnusedViewer(isForMyBus)
    if #viewerPool == 0 then return nil end
    local used = {}
    for _, info in pairs(assignedNpcs) do
        used[info.name] = true
    end
    if isForMyBus then
        for _, v in ipairs(viewerPool) do
            if not used[v.name] and v.wantsRide then return v end
        end
        if not onlyCommandJoin then
            for _, v in ipairs(viewerPool) do
                if not used[v.name] then return v end
            end
        end
        return nil
    end
    if onlyCommandJoin then return nil end
    for _, v in ipairs(viewerPool) do
        if not used[v.name] and not v.wantsRide then return v end
    end
    return nil
end

local function updateCrowd()
    if not inWorld then return end
    loadViewerPool()

    local myBus = getMyBus()
    local myBusAddr = myBus and myBus:GetAddress() or nil
    local camLoc = getCameraLocation()
    local npcs = FindAllOf("BP_ModularCharacterNPC_C")
    if not npcs then return end

    local assignMaxDistSq = ASSIGN_MAX_DIST_CM * ASSIGN_MAX_DIST_CM
    local releaseDistSq   = RELEASE_DIST_CM * RELEASE_DIST_CM

    local activeAddrs = {}
    local passengerList = {}
    local candidates = {}

    for _, npc in ipairs(npcs) do
        if npc and npc:IsValid() then
            local addr = npc:GetAddress()
            local okEnter, shouldEnterVal = pcall(function() return npc["Should Enter"] end)
            local shouldEnter = (okEnter and shouldEnterVal == true)

            local okBus, busObj = pcall(function() return npc["Bus to Take"] end)
            local busObjValid = (okBus and busObj and busObj:IsValid())
            local busToTakeIsMyBus = (myBusAddr ~= nil and busObjValid and busObj:GetAddress() == myBusAddr)

            local okAtt, attachParent = pcall(function() return npc:GetAttachParentActor() end)
            local attachedToMyBus = false
            local attachedToOther = false
            if okAtt and attachParent and attachParent:IsValid() then
                local attAddr = attachParent:GetAddress()
                if myBusAddr and attAddr == myBusAddr then
                    attachedToMyBus = true
                else
                    local okP2, att2 = pcall(function() return attachParent:GetAttachParentActor() end)
                    if myBusAddr and okP2 and att2 and att2:IsValid() and att2:GetAddress() == myBusAddr then
                        attachedToMyBus = true
                    else
                        attachedToOther = true
                    end
                end
            end

            local wantsTicket = false
            local busEntered = false
            local okPdo, pdo = pcall(function() return npc["PassengerDataObj"] end)
            if okPdo and pdo and pdo:IsValid() then
                local okWtb, wtb = pcall(function() return pdo["Wants Ticket Buy"] end)
                if okWtb and wtb == true then wantsTicket = true end
                local okBe, be = pcall(function() return pdo["Bus Entered"] end)
                if okBe and be == true then busEntered = true end
            end

            local inMyBus = attachedToMyBus or (busEntered and busToTakeIsMyBus and shouldEnter and not attachedToOther)
            local inOtherBus = (not inMyBus) and ((busObjValid and not busToTakeIsMyBus) or (busEntered and not busToTakeIsMyBus) or (attachedToOther and busEntered))

            local state = "WALK"
            if inMyBus then
                state = "BUS"
            elseif inOtherBus then
                state = "OTHER"
            elseif busToTakeIsMyBus and shouldEnter then
                state = "WAIT"
            end

            local distSq = 0.0
            if camLoc then
                local okL, nLoc = pcall(function() return npc:K2_GetActorLocation() end)
                if okL and nLoc then
                    distSq = getDistSq(nLoc, camLoc)
                end
            end

            local alreadyAssigned = (assignedNpcs[addr] ~= nil)
            local isTrackedNpc = (alreadyAssigned and trackedUser ~= "" and assignedNpcs[addr].name:lower() == trackedUser:lower())

            local keepOrAssign = inMyBus or isTrackedNpc or (alreadyAssigned and distSq <= releaseDistSq) or (not alreadyAssigned and distSq <= assignMaxDistSq)

            if keepOrAssign then
                table.insert(candidates, {
                    npc = npc,
                    addr = addr,
                    distSq = distSq,
                    prio = (state == "WAIT" and 1 or (state == "BUS" and 2 or (state == "OTHER" and 3 or 4))),
                    state = state,
                    inMyBus = inMyBus,
                    wantsTicket = wantsTicket
                })
            end
        end
    end

    local dBus, dWait, dOth, dWalk = 0, 0, 0, 0
    for _, c in ipairs(candidates) do if c.state == "BUS" then dBus=dBus+1 elseif c.state == "WAIT" then dWait=dWait+1 elseif c.state == "OTHER" then dOth=dOth+1 else dWalk=dWalk+1 end end
    local dbgKey = string.format("bus=%s npcs=%d BUS=%d WAIT=%d OTH=%d WALK=%d pool=%d", tostring(myBusAddr ~= nil), #npcs, dBus, dWait, dOth, dWalk, #viewerPool)
    if dbgKey ~= lastCrowdDbg then lastCrowdDbg = dbgKey; print("[TheBusTwitch] " .. dbgKey .. "\n") end
    table.sort(candidates, function(a, b) if a.prio ~= b.prio then return a.prio < b.prio end return a.distSq < b.distSq end)

    for _, item in ipairs(candidates) do
        local npc = item.npc
        local addr = item.addr
        activeAddrs[addr] = true

        if not assignedNpcs[addr] then
            local viewer = pickUnusedViewer(item.state == "WAIT" or item.state == "BUS")
            if viewer then
                local badges = {}
                if viewer.role and viewer.role ~= "" and viewer.role ~= "VIEWER" then
                    table.insert(badges, viewer.role)
                end
                if viewer.subMonths and viewer.subMonths > 0 then
                    table.insert(badges, tostring(viewer.subMonths) .. "M")
                end
                if viewer.partner then
                    table.insert(badges, "PARTNER")
                end
                local prefix = (#badges > 0) and ("[" .. table.concat(badges, " ") .. "] ") or ""
                local label = prefix .. viewer.name

                local okPdo, pdo = pcall(function() return npc["PassengerDataObj"] end)
                if okPdo and pdo and pdo:IsValid() then
                    pcall(function()
                        pdo["First Name of the Passenger"] = FName(viewer.name)
                        pdo["Name of the Passenger"] = FName(viewer.role ~= "" and viewer.role or "Viewer")
                    end)
                end

                local tagComp = attachNametag(npc, label, viewer.role, viewer.color)
                assignedNpcs[addr] = {
                    npc         = npc,
                    name        = viewer.name,
                    role        = viewer.role,
                    subMonths   = viewer.subMonths or 0,
                    partner     = viewer.partner == true,
                    color       = viewer.color or "",
                    baseLabel   = label,
                    tagComp     = tagComp,
                    bubbleText  = nil,
                    bubbleUntil = 0,
                    inMyBus     = item.inMyBus,
                    inBusTicks  = item.inMyBus and 1 or 0,
                    wasInMyBus  = false,
                    outTicks    = 0,
                    rideDone    = false,
                    distSq      = item.distSq
                }
            end
        end

        local info = assignedNpcs[addr]
        if info then
            info.inMyBus = item.inMyBus
            if item.inMyBus then
                info.inBusTicks = (info.inBusTicks or 0) + 1
                info.outTicks = 0
                if info.inBusTicks >= 4 then info.wasInMyBus = true end
            elseif info.wasInMyBus and not info.rideDone and item.state ~= "WAIT" then
                info.outTicks = (info.outTicks or 0) + 1
                if info.outTicks >= 12 then
                    info.rideDone = true
                    if info.wantsRide then
                        info.wantsRide = false
                        completedRideCount[info.name] = (completedRideCount[info.name] or 0) + 1
                    end
                end
            end
            info.distSq = item.distSq

            if showNametags and (not info.tagComp or not info.tagComp:IsValid()) then
                info.tagComp = attachNametag(npc, info.baseLabel, info.role, info.color)
                info.lastZ = nil
                info.lastTrkLabel = nil
            end

            if info.tagComp and info.tagComp:IsValid() then
                if info.bubbleText and os.clock() > info.bubbleUntil then
                    info.bubbleText = nil
                    info.lastTrkLabel = nil
                    pcall(function() info.tagComp:K2_SetText(FText(info.baseLabel)) end)
                end
                local isTrk = (trackedUser ~= "" and info.name:lower() == trackedUser:lower())
                local visible = showNametags and (item.inMyBus or isTrk or item.distSq <= (NAMETAG_SHOW_DIST_CM * NAMETAG_SHOW_DIST_CM))
                pcall(function() info.tagComp:SetVisibility(visible, false) end)
            end

            table.insert(passengerList, string.format(
                '{"name":"%s","role":"%s","subMonths":%d,"partner":%s,"color":"%s","state":"%s","myBus":%s,"inBus":%s,"ticket":%s}',
                escapeJson(info.name),
                escapeJson(info.role),
                tonumber(info.subMonths) or 0,
                tostring(info.partner == true),
                escapeJson(info.color or ""),
                item.state,
                tostring(item.state == "BUS" or item.state == "WAIT"),
                tostring(item.inMyBus),
                tostring(item.wantsTicket)
            ))
        end
    end

    for addr, info in pairs(assignedNpcs) do
        if not activeAddrs[addr] then
            if info.wasInMyBus and not info.rideDone and info.wantsRide then completedRideCount[info.name] = (completedRideCount[info.name] or 0) + 1 end
            destroyNpcExtras(info)
            assignedNpcs[addr] = nil
        end
    end

    local compParts = {}
    for cName, cCnt in pairs(completedRideCount) do
        table.insert(compParts, string.format('"%s":%d', escapeJson(cName), cCnt))
    end
    local f = io.open(statusFile, "w")
    if f then
        f:write(string.format('{"inWorld":true,"passengers":[%s],"completed":{%s}}', table.concat(passengerList, ","), table.concat(compParts, ",")))
        f:close()
    end
end

local function updateNametagTransforms()
    if not inWorld or not showNametags then return end
    if next(assignedNpcs) == nil then return end

    local camYaw = nil
    local camLoc = nil
    pcall(function()
        local pc = FindFirstOf("PlayerController")
        if pc and pc:IsValid() and pc.PlayerCameraManager and pc.PlayerCameraManager:IsValid() then
            camYaw = pc.PlayerCameraManager:GetCameraRotation().Yaw
            camLoc = pc.PlayerCameraManager:GetCameraLocation()
        end
    end)

    local maxTagDistSq = NAMETAG_SHOW_DIST_CM * NAMETAG_SHOW_DIST_CM

    for _, info in pairs(assignedNpcs) do
        local npc = info.npc
        local tc  = info.tagComp
        if npc and npc:IsValid() and tc and tc:IsValid() then
            local okDes, isDes = pcall(function() return npc:IsActorBeingDestroyed() end)
            if okDes and isDes == true then
                info.npc = nil; info.tagComp = nil
            else
            local isTracked = (trackedUser ~= "" and info.name and info.name:lower() == trackedUser:lower())
            if isTracked then
                if not info.trackLight or not info.trackLight:IsValid() then
                    pcall(function()
                        local plClass = StaticFindObject("/Script/Engine.PointLightComponent")
                        if plClass and plClass:IsValid() then
                            local pl = npc:AddComponentByClass(
                                plClass,
                                false,
                                {
                                    Rotation = { X = 0.0, Y = 0.0, Z = 0.0, W = 1.0 },
                                    Translation = { X = 0.0, Y = 0.0, Z = 90.0 },
                                    Scale3D = { X = 1.0, Y = 1.0, Z = 1.0 }
                                },
                                false
                            )
                            if pl and pl:IsValid() then
                                pcall(function() pl:SetIntensity(65000.0) end)
                                pcall(function() pl:SetAttenuationRadius(500.0) end)
                                pcall(function() pl:SetLightColor({ R = 0.0, G = 1.0, B = 1.0, A = 1.0 }, true) end)
                                pcall(function() pl:SetCastShadows(false) end)
                                info.trackLight = pl
                            end
                        end
                    end)
                end
                if not info.wasTracked then
                    info.wasTracked = true
                    pcall(function() tc:SetWorldSize(10.5) end)
                    pcall(function() tc:SetTextRenderColor({ R = 0, G = 255, B = 255, A = 255 }) end)
                    pcall(function() tc:SetVisibility(true, false) end)
                end
                local distTxt = ""
                if camLoc then
                    local okL, nLoc = pcall(function() return npc:K2_GetActorLocation() end)
                    if okL and nLoc then
                        local dm = math.floor(math.sqrt(getDistSq(nLoc, camLoc)) / 100.0 + 0.5)
                        distTxt = string.format(" (%dm)", dm)
                    end
                end
                local trkLabel = ">>> " .. info.baseLabel .. distTxt .. " <<<"
                if info.bubbleText then trkLabel = trkLabel .. "\n" .. wrapBubbleText(info.bubbleText, 30) end
                if info.lastTrkLabel ~= trkLabel then
                    info.lastTrkLabel = trkLabel
                    pcall(function() tc:K2_SetText(FText(trkLabel)) end)
                end
            elseif info.wasTracked then
                info.wasTracked = false
                info.lastTrkLabel = nil
                if info.trackLight and info.trackLight:IsValid() then
                    pcall(function() info.trackLight:K2_DestroyComponent(info.trackLight) end)
                end
                info.trackLight = nil
                pcall(function() tc:SetWorldSize(6.5) end)
                pcall(function() tc:SetTextRenderColor(getRoleColor(info.role, info.color)) end)
                local restoreTxt = info.bubbleText and (info.baseLabel .. "\n" .. wrapBubbleText(info.bubbleText, 30)) or info.baseLabel
                pcall(function() tc:K2_SetText(FText(restoreTxt)) end)
            end

            if isTracked or info.inMyBus or (info.distSq or 0) <= maxTagDistSq then
                local isSeated = false
                local isFemale = false
                local okSitRep, sitRep = pcall(function() return npc["Sitting Rep"] end)
                if okSitRep and sitRep == true then isSeated = true end

                local okPdo, pdo = pcall(function() return npc["PassengerDataObj"] end)
                if okPdo and pdo and pdo:IsValid() then
                    if not isSeated then
                        local okSitPdo, sitPdo = pcall(function() return pdo["sitting"] end)
                        if okSitPdo and sitPdo == true then isSeated = true end
                    end
                    local okFem, fem = pcall(function() return pdo["Female"] end)
                    if okFem and fem == true then isFemale = true end
                end

                local targetZ
                if isSeated then
                    targetZ = isFemale and 70.0 or 78.0
                else
                    targetZ = isFemale and 98.0 or 110.0
                end
                if info.lastZ ~= targetZ then
                    pcall(function()
                        tc:K2_SetRelativeLocation({ X = 0.0, Y = 0.0, Z = targetZ }, false, {}, true)
                    end)
                    info.lastZ = targetZ
                end
                if camYaw then
                    local okRot, errRot = pcall(function()
                        tc:K2_SetWorldRotation({ Pitch = 0.0, Yaw = camYaw + 180.0, Roll = 0.0 }, false, {}, true)
                    end)
                    if not okRot and not loggedRotErr then
                        loggedRotErr = true
                        print("[TheBusTwitch] Rotation ERROR: " .. tostring(errRot) .. "\n")
                    end
                end
            end
            end
        end
    end
end

RegisterHook("/Script/Engine.PlayerController:ClientRestart", function(Context)
    inWorld = true
end)

LoopAsync(120, function()
    if not inTick then
        inTick = true
        ExecuteInGameThread(function()
            if not inWorld then
                local pc = FindFirstOf("PlayerController")
                if pc and pc:IsValid() then
                    local okP, pawn = pcall(function() return pc.Pawn end)
                    if okP and pawn and pawn:IsValid() then
                        inWorld = true
                    end
                end
            end
            if inWorld then
                pcall(updateNametagTransforms)
                tickCounter = tickCounter + 1
                if tickCounter >= 6 then
                    tickCounter = 0
                    local okC, errC = pcall(updateCrowd); if not okC then print("[TheBusTwitch] ERR: " .. tostring(errC) .. "\n") end
                end
            end
            inTick = false
        end)
    end
    return false
end)

local f = io.open(statusFile, "w")
if f then
    f:write('{"inWorld":false,"passengers":[]}')
    f:close()
end

os.execute('start "" "' .. modDir .. '\\Menu\\TheBusTwitch.exe" -AutoStarted')
print("[TheBusTwitch] Mod loaded.\n")