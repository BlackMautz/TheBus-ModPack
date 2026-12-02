-- TheBusTwitch UE4SS Mod
-- Assigns Twitch viewers to BP_ModularCharacterNPC_C passengers and renders 3D TextRenderComponent nametags.

local modDir = debug.getinfo(1, "S").source:match("^@?(.*)[\\/]Scripts[\\/]")
local ipcDir = modDir .. "\\ipc"
os.execute('mkdir "' .. ipcDir .. '" 2>nul')

local queueFile  = ipcDir .. "\\viewer_queue.json"
local statusFile = ipcDir .. "\\crowd_status.json"

local inWorld = false
local lastBus = nil
local viewerPool = {}       -- list of { name, role, msg, msgId }
local lastSeenMsgId = {}    -- viewerName -> last msgId
local assignedNpcs = {}     -- npcAddr -> { npc, name, role, baseLabel, tagComp, bubbleText, bubbleUntil }
local showNametags = true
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

local function loadViewerPool()
    local raw = readFileAll(queueFile)
    if not raw or raw == "" then return end

    local newShow = raw:match('"showNametags"%s*:%s*(true|false)')
    if newShow ~= nil then showNametags = (newShow == "true") end

    local newTracked = raw:match('"trackedUser"%s*:%s*"([^"]*)"')
    if newTracked ~= nil then trackedUser = newTracked end

    local list = {}
    for block in raw:gmatch("{[^}]+}") do
        local name      = block:match('"name"%s*:%s*"([^"]+)"')
        local role      = block:match('"role"%s*:%s*"([^"]*)"') or "VIEWER"
        local subMonths = tonumber(block:match('"subMonths"%s*:%s*(%d+)')) or 0
        local partner   = (block:match('"partner"%s*:%s*(true)') ~= nil)
        local colorHex  = block:match('"color"%s*:%s*"([^"]*)"') or ""
        local msg       = block:match('"msg"%s*:%s*"([^"]*)"') or ""
        local msgId     = tonumber(block:match('"msgId"%s*:%s*(%d+)')) or 0
        if name then
            table.insert(list, { name = name, role = role, subMonths = subMonths, partner = partner, color = colorHex, msg = msg, msgId = msgId })
            if msg ~= "" and msgId > (lastSeenMsgId[name] or 0) then
                lastSeenMsgId[name] = msgId
                -- Trigger speech bubble on any assigned NPC for this viewer
                for _, info in pairs(assignedNpcs) do
                    if info.name == name then
                        info.bubbleText = msg
                        info.bubbleUntil = os.clock() + 8.0
                        if info.tagComp and info.tagComp:IsValid() then
                            pcall(function()
                                info.tagComp:K2_SetText(FText(info.baseLabel .. '\n"' .. msg .. '"'))
                            end)
                        end
                    end
                end
            end
        end
    end
    if #list > 0 then
        if #list ~= #viewerPool then
            print(string.format("[TheBusTwitch] Viewer pool updated: %d viewers\n", #list))
        end
        viewerPool = list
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
    if lastBus and lastBus:IsValid() then return lastBus end
    return nil
end

local function parseHexColor(hex)
    if type(hex) ~= "string" then return nil end
    local r, g, b = hex:match("^#(%x%x)(%x%x)(%x%x)$")
    if r and g and b then
        return { R = tonumber(r, 16), G = tonumber(g, 16), B = tonumber(b, 16), A = 255 }
    end
    return nil
end

local function attachNametag(npc, displayText, role, colorHex)
    if not showNametags then return nil end
    local ok, comp = pcall(function()
        local tcClass = StaticFindObject("/Script/Engine.TextRenderComponent")
        if not tcClass or not tcClass:IsValid() then
            error("TextRenderComponent class not found")
        end

        -- Reuse existing TextRenderComponent on this NPC if already present (prevents duplicates!)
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
        tr:SetHorizontalAlignment(1) -- EHTA_Center
        pcall(function() tr:SetVerticalAlignment(2) end) -- EVRTA_TextBottom (Sprechblase waechst nach OBEN!)
        tr:SetWorldSize(6.5)
        pcall(function() tr:SetCastShadow(false) end)
        local color = { R = 255, G = 255, B = 255, A = 255 }
        if role == "MOD" then color = { R = 0, G = 255, B = 127, A = 255 }
        elseif role == "VIP" then color = { R = 255, G = 105, B = 180, A = 255 }
        elseif role == "FOUNDER" or role == "SUB" then color = { R = 255, G = 215, B = 0, A = 255 }
        else
            local parsed = parseHexColor(colorHex)
            if parsed then color = parsed end
        end
        pcall(function() tr:SetTextRenderColor(color) end)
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

local function pickUnusedViewer()
    if #viewerPool == 0 then return nil end
    local used = {}
    for _, info in pairs(assignedNpcs) do
        used[info.name] = true
    end
    for _, v in ipairs(viewerPool) do
        if not used[v.name] then
            return v
        end
    end
    return nil
end

local function updateCrowd()
    if not inWorld then return end
    loadViewerPool()

    local myBus = getMyBus()
    local myBusAddr = myBus and myBus:GetAddress() or nil
    local npcs = FindAllOf("BP_ModularCharacterNPC_C")
    if not npcs then return end

    local activeAddrs = {}
    local passengerList = {}
    local candidates = {}

    for _, npc in ipairs(npcs) do
        if npc and npc:IsValid() then
            local okEnter, shouldEnter = pcall(function() return npc["Should Enter"] end)
            if okEnter and shouldEnter == true then
                local okBus, busObj       = pcall(function() return npc["Bus to Take"] end)
                local okAtt, attachParent = pcall(function() return npc:GetAttachParentActor() end)
                local isAttached = okAtt and attachParent and attachParent:IsValid()
                local isMyBus = false
                if myBusAddr then
                    if isAttached and attachParent:GetAddress() == myBusAddr then
                        isMyBus = true
                    elseif okBus and busObj and busObj:IsValid() and busObj:GetAddress() == myBusAddr then
                        isMyBus = true
                    elseif not okBus or not busObj or not busObj:IsValid() then
                        isMyBus = true
                    end
                else
                    isMyBus = true
                end
                table.insert(candidates, { npc = npc, addr = npc:GetAddress(), isMyBus = isMyBus, isAttached = isAttached })
            end
        end
    end

    -- Prioritize my bus first, then other buses/lines
    table.sort(candidates, function(a, b) return (a.isMyBus and not b.isMyBus) end)

    for _, item in ipairs(candidates) do
        local npc = item.npc
        local addr = item.addr
        local isAttached = item.isAttached
        activeAddrs[addr] = true

        if not assignedNpcs[addr] then
            local viewer = pickUnusedViewer()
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
                    bubbleUntil = 0
                }
                print(string.format("[TheBusTwitch] Assigned %s to NPC %s (myBus=%s)\n", label, npc:GetFullName(), tostring(item.isMyBus)))
            end
        end

                local info = assignedNpcs[addr]
                if info then
                    local wantsTicket = false
                    local busEntered = false
                    local okPdo, pdo = pcall(function() return npc["PassengerDataObj"] end)
                    if okPdo and pdo and pdo:IsValid() then
                        local okWtb, wtb = pcall(function() return pdo["Wants Ticket Buy"] end)
                        if okWtb and wtb == true then wantsTicket = true end
                        local okBe, be = pcall(function() return pdo["Bus Entered"] end)
                        if okBe and be == true then busEntered = true end
                    end

                    if info.tagComp and info.tagComp:IsValid() then
                        info.isAttached = isAttached
                        if info.bubbleText and os.clock() > info.bubbleUntil then
                            info.bubbleText = nil
                            pcall(function() info.tagComp:K2_SetText(FText(info.baseLabel)) end)
                        end
                        pcall(function() info.tagComp:SetVisibility(showNametags, false) end)
                    end

                    table.insert(passengerList, string.format(
                        '{"name":"%s","role":"%s","subMonths":%d,"partner":%s,"color":"%s","myBus":%s,"inBus":%s,"ticket":%s}',
                        escapeJson(info.name),
                        escapeJson(info.role),
                        tonumber(info.subMonths) or 0,
                        tostring(info.partner == true),
                        escapeJson(info.color or ""),
                        tostring(item.isMyBus == true),
                        tostring((isAttached == true) or busEntered),
                        tostring(wantsTicket)
                    ))
                end
    end

    -- Clean up only truly despawned/invalid NPCs (and destroy their old tagComp)
    for addr, info in pairs(assignedNpcs) do
        if not activeAddrs[addr] then
            if not info.npc or not info.npc:IsValid() then
                if info.tagComp and info.tagComp:IsValid() then
                    pcall(function() info.tagComp:K2_DestroyComponent(info.tagComp) end)
                end
                if info.trackLight and info.trackLight:IsValid() then
                    pcall(function() info.trackLight:K2_DestroyComponent(info.trackLight) end)
                end
                assignedNpcs[addr] = nil
            end
        end
    end

    local f = io.open(statusFile, "w")
    if f then
        f:write(string.format('{"inWorld":true,"passengers":[%s]}', table.concat(passengerList, ",")))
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

    for _, info in pairs(assignedNpcs) do
        local npc = info.npc
        local tc  = info.tagComp
        if npc and npc:IsValid() and tc and tc:IsValid() then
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
                end
                local distTxt = ""
                if camLoc then
                    local okL, nLoc = pcall(function() return npc:K2_GetActorLocation() end)
                    if okL and nLoc then
                        local dx = nLoc.X - camLoc.X
                        local dy = nLoc.Y - camLoc.Y
                        local dz = nLoc.Z - camLoc.Z
                        local dm = math.floor(math.sqrt(dx * dx + dy * dy + dz * dz) / 100.0 + 0.5)
                        distTxt = string.format(" (%dm)", dm)
                    end
                end
                local trkLabel = ">>> " .. info.baseLabel .. distTxt .. " <<<"
                if info.bubbleText then trkLabel = trkLabel .. '\n"' .. info.bubbleText .. '"' end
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
                local col = { R = 255, G = 255, B = 255, A = 255 }
                if info.role == "MOD" then col = { R = 0, G = 255, B = 127, A = 255 }
                elseif info.role == "VIP" then col = { R = 255, G = 105, B = 180, A = 255 }
                elseif info.role == "FOUNDER" or info.role == "SUB" then col = { R = 255, G = 215, B = 0, A = 255 }
                else
                    local parsed = parseHexColor(info.color)
                    if parsed then col = parsed end
                end
                pcall(function() tc:SetTextRenderColor(col) end)
                local restoreTxt = info.bubbleText and (info.baseLabel .. '\n"' .. info.bubbleText .. '"') or info.baseLabel
                pcall(function() tc:K2_SetText(FText(restoreTxt)) end)
            end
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

RegisterHook("/Script/Engine.PlayerController:ClientRestart", function(Context)
    inWorld = true
end)

-- EIN einziger Loop (kein Race Condition zwischen 2 LoopAsync Threads!) mit inTick-Guard
LoopAsync(65, function()
    if inWorld and not inTick then
        inTick = true
        ExecuteInGameThread(function()
            pcall(updateNametagTransforms)
            tickCounter = tickCounter + 1
            if tickCounter >= 6 then
                tickCounter = 0
                pcall(updateCrowd)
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
