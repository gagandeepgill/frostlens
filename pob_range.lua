-- Scoped to the local ExileLens worker. The pinned PoB parser otherwise
-- reads "Projectile" as ProjectileCount and leaves "Range" unparsed.
local parse = modLib.parseMod
function modLib.parseMod(line, ...)
    if line:lower() == "50% reduced projectile range" then
        return { modLib.createMod("ProjectileRange", "INC", -50) }
    end
    return parse(line, ...)
end

-- Track the active skill, not a second parse of the item in isolation.
-- Reach is a multiplier. It is neither attack speed nor a DPS penalty.
local function reading(env)
    local player = env.player
    local item = player.itemList["Weapon 1"]
    local skill = player.mainSkill
    if not item or not skill or not skill.skillModList then return { invalid = true } end
    local factor = calcLib.mod(skill.skillModList, skill.skillCfg, "ProjectileRange")
    local weapon = player.weaponData1
    return {
        base = item.baseName, name = item.name, quality = item.quality,
        reach = factor, low = weapon.PhysicalMin, high = weapon.PhysicalMax,
        speed = weapon.AttackRate,
        bonded = env.modDB:Flag(nil, "CanUseBonded") or env.modDB:Flag(nil, "SocketedIdolsUseBondedModifiers")
    }
end

local history, calculations, original
function frostBegin()
    local tab = build.calcsTab
    history = { reading(tab.mainEnv) }
    calculations = tab.calcs
    original = calculations.buildOutput
    calculations.buildOutput = function(...)
        local env = original(...)
        if env.mode == "MAIN" then history[#history + 1] = reading(env) end
        return env
    end
end

function frostEnd()
    calculations.buildOutput = original
    original, calculations = nil, nil
    history[#history + 1] = reading(build.calcsTab.mainEnv)
    local result = require("dkjson").encode(history)
    history = nil
    return result
end

-- card-v1: what PoB itself computes for an item built from the card rows.
-- The worker compares these with the numbers printed on the same card.
function frostCard(raw)
    local item = new("Item")
    item:ParseRaw(raw)
    local data = item.base and item.base.armour and item.armourData or {}
    -- card-v2: the weapon numbers PoB computes for weapon set 1.
    local weapon = item.base and item.base.weapon and item.weaponData and item.weaponData[1] or {}
    return require("dkjson").encode({
        quality = item.quality or 0,
        armour = data.Armour or 0, evasion = data.Evasion or 0,
        energy_shield = data.EnergyShield or 0, ward = data.Ward or 0,
        physical_min = weapon.PhysicalMin or 0, physical_max = weapon.PhysicalMax or 0,
        fire_min = weapon.FireMin or 0, fire_max = weapon.FireMax or 0,
        cold_min = weapon.ColdMin or 0, cold_max = weapon.ColdMax or 0,
        lightning_min = weapon.LightningMin or 0, lightning_max = weapon.LightningMax or 0,
        chaos_min = weapon.ChaosMin or 0, chaos_max = weapon.ChaosMax or 0,
        crit = weapon.CritChance or 0, speed = weapon.AttackRate or 0,
    })
end

-- Saved worn items with filled runes: their Bonded lines are left out of the
-- comparison, so refuse a build that can use Bonded modifiers.
function frostBonded()
    local modDB = build.calcsTab.mainEnv.modDB
    return require("dkjson").encode(
        (modDB:Flag(nil, "CanUseBonded") or modDB:Flag(nil, "SocketedIdolsUseBondedModifiers")) and true or false)
end

-- card-v1 two-number rows: count PoB's single-line item modifiers whose text,
-- lower-cased, equals the line and whose weights let them roll on the base
-- (the first weight key the base has, or "default", decides). -1: unknown base.
function frostAffix(baseName, line)
    -- data.itemBases is keyed by metadata id; look the base up by its display name.
    local base = data.getItemBase(baseName)
    if not base then return require("dkjson").encode(-1) end
    local found = 0
    for _, mod in pairs(data.itemMods.Item) do
        if mod[1] and not mod[2] and (mod.type == "Prefix" or mod.type == "Suffix") and mod[1]:lower() == line then
            for i, weightKey in ipairs(mod.weightKey or { }) do
                if weightKey == "default" or base.tags[weightKey] then
                    if (mod.weightVal[i] or 0) > 0 then found = found + 1 end
                    break
                end
            end
        end
    end
    return require("dkjson").encode(found)
end

-- card-plain: a plain Shift card prints a roll without its range. Count the
-- prefix and suffix tiers that can roll on this base, have this exact text
-- and hold every printed number inside the tier's own range. Zero means the
-- row is a misread or a modifier PoB does not have.
local function escape(text)
    return (text:gsub("[%^%$%(%)%%%.%[%]%*%+%-%?]", "%%%0"))
end
function frostRollable(baseName, line)
    local base = data.getItemBase(baseName)
    if not base then return require("dkjson").encode(-1) end
    local found = 0
    for _, mod in pairs(data.itemMods.Item) do
        if mod[1] and not mod[2] and (mod.type == "Prefix" or mod.type == "Suffix") then
            local rollable = false
            for i, weightKey in ipairs(mod.weightKey or { }) do
                if weightKey == "default" or base.tags[weightKey] then
                    rollable = (mod.weightVal[i] or 0) > 0
                    break
                end
            end
            if rollable then
                local text = mod[1]:lower()
                local pattern, ranges, at = "^", { }, 1
                while true do
                    local s, e, lo, hi = text:find("%((%d+)%-(%d+)%)", at)
                    if not s then break end
                    pattern = pattern .. escape(text:sub(at, s - 1)) .. "(%d+)"
                    ranges[#ranges + 1] = { tonumber(lo), tonumber(hi) }
                    at = e + 1
                end
                pattern = pattern .. escape(text:sub(at)) .. "$"
                if #ranges == 0 then
                    if line == text then found = found + 1 end
                else
                    local values = { line:match(pattern) }
                    if #values == #ranges then
                        local inside = true
                        for i, range in ipairs(ranges) do
                            local v = tonumber(values[i])
                            if not v or v < range[1] or v > range[2] then inside = false end
                        end
                        if inside then found = found + 1 end
                    end
                end
            end
        end
    end
    return require("dkjson").encode(found)
end
