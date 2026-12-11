/*
    Magazine Check Interrupt - Seamlessly transition from a magazine check to a reload!
    Copyright (C) 2026  ozen-m

    This program is free software: you can redistribute it and/or modify
    it under the terms of the GNU General Public License as published by
    the Free Software Foundation, either version 3 of the License, or
    (at your option) any later version.

    This program is distributed in the hope that it will be useful,
    but WITHOUT ANY WARRANTY; without even the implied warranty of
    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
    GNU General Public License for more details.

    You should have received a copy of the GNU General Public License
    along with this program.  If not, see <https://www.gnu.org/licenses/>.
*/

using System;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using MagCheckInterrupt.External;
using MagCheckInterrupt.Utils;
using SPTushonka.Reflection.Il2Cpp;
using SPTushonka.Reflection.Patching;
using UnityEngine;

namespace MagCheckInterrupt;

[BepInPlugin("com.ozen.magcheckinterrupt", "Magazine Check Interrupt", "2.0.0")]
[BepInDependency("com.fika.core", BepInDependency.DependencyFlags.SoftDependency)]
[BepInDependency("com.tyfon.uifixes", BepInDependency.DependencyFlags.SoftDependency)]
public class MagCheckInterrupt : BasePlugin
{
    public override void Load()
    {
        L.SetLogger(Log);

        Application.add_quitting(new Action(FikaHandler.RestoreConfig));
        Il2CppInjection.RegisterAll(typeof(MagCheckInterrupt).Assembly, Log);
        ConfigUtil.Init(Config);
        var patchManager = new PatchManager(this, true);
        patchManager.EnablePatches();

        if (IL2CPPChainloader.Instance.Plugins.ContainsKey("com.fika.core"))
        {
            FikaHandler.Init();
        }
        if (IL2CPPChainloader.Instance.Plugins.ContainsKey("com.tyfon.uifixes"))
        {
            UIFixes.Init(patchManager);
        }
    }
}
