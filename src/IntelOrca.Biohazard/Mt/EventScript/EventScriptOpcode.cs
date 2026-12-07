namespace IntelOrca.Biohazard.Mt.EventScript
{
    /// <summary>
    /// Room script (<c>.bes2</c>) opcodes (<c>0x000..0x139</c>) from the Resident Evil 0 HD
    /// opcode table (<c>re0hd.exe</c> Jan 28 2025 build, <c>0xCD57D8</c>).
    /// </summary>
    /// <remarks>
    /// Note that <see cref="NotOnSomeBody"/> (<c>0x0B6</c>) and <see cref="NotOnSomebody"/>
    /// (<c>0x0BA</c>) differ only in casing.
    /// </remarks>
    public enum EventScriptOpcode : ushort
    {
        /// <summary>Opcode 0x000, operands: <c>(none)</c>.</summary>
        nop = 0x000,
        /// <summary>Opcode 0x001, operands: <c>(none)</c>.</summary>
        frame = 0x001,
        /// <summary>Opcode 0x002, operands: <c>U2</c>.</summary>
        wait = 0x002,
        /// <summary>Opcode 0x003, operands: <c>U2U2</c>.</summary>
        wait_movie = 0x003,
        /// <summary>Opcode 0x004, operands: <c>U2</c>.</summary>
        jmp = 0x004,
        /// <summary>Opcode 0x005, operands: <c>(none)</c>.</summary>
        exit = 0x005,
        /// <summary>Opcode 0x006, operands: <c>U2</c>.</summary>
        je = 0x006,
        /// <summary>Opcode 0x007, operands: <c>U2</c>.</summary>
        jl = 0x007,
        /// <summary>Opcode 0x008, operands: <c>U2</c>.</summary>
        jg = 0x008,
        /// <summary>Opcode 0x009, operands: <c>U2U2</c>.</summary>
        loop = 0x009,
        /// <summary>Opcode 0x00A, operands: <c>U2Rn</c>.</summary>
        loopReg = 0x00A,
        /// <summary>Opcode 0x00B, operands: <c>U4</c>.</summary>
        call = 0x00B,
        /// <summary>Opcode 0x00C, operands: <c>U4</c>.</summary>
        exec = 0x00C,
        /// <summary>Opcode 0x00D, operands: <c>U2</c>.</summary>
        gosub = 0x00D,
        /// <summary>Opcode 0x00E, operands: <c>(none)</c>.</summary>
        ret = 0x00E,
        /// <summary>Opcode 0x00F, operands: <c>S4</c>.</summary>
        CmpResult = 0x00F,
        /// <summary>Opcode 0x010, operands: <c>RnS4</c>.</summary>
        CmpRegImm = 0x010,
        /// <summary>Opcode 0x011, operands: <c>S4</c>.</summary>
        CmpLoopImm = 0x011,
        /// <summary>Opcode 0x012, operands: <c>F4</c>.</summary>
        CmpResultFloat = 0x012,
        /// <summary>Opcode 0x013, operands: <c>Fn</c>.</summary>
        CmpResultFlag = 0x013,
        /// <summary>Opcode 0x014, operands: <c>Fn</c>.</summary>
        ResFlag = 0x014,
        /// <summary>Opcode 0x015, operands: <c>FnU1</c>.</summary>
        ResFlagMB = 0x015,
        /// <summary>Opcode 0x016, operands: <c>Fn</c>.</summary>
        ResFlagF = 0x016,
        /// <summary>Opcode 0x017, operands: <c>Rn</c>.</summary>
        ResReg = 0x017,
        /// <summary>Opcode 0x018, operands: <c>(none)</c>.</summary>
        ResLoop = 0x018,
        /// <summary>Opcode 0x019, operands: <c>U2</c>.</summary>
        ResRand = 0x019,
        /// <summary>Opcode 0x01A, operands: <c>U2</c>.</summary>
        ResParam = 0x01A,
        /// <summary>Opcode 0x01B, operands: <c>Rn</c>.</summary>
        RegRes = 0x01B,
        /// <summary>Opcode 0x01C, operands: <c>RnF4</c>.</summary>
        RegImm = 0x01C,
        /// <summary>Opcode 0x01D, operands: <c>RnFn</c>.</summary>
        RegFlag = 0x01D,
        /// <summary>Opcode 0x01E, operands: <c>RnFnU1</c>.</summary>
        RegFlagMB = 0x01E,
        /// <summary>Opcode 0x01F, operands: <c>U2FnU1</c>.</summary>
        ParamFlagMB = 0x01F,
        /// <summary>Opcode 0x020, operands: <c>U2FnU1</c>.</summary>
        FlagParamMB = 0x020,
        /// <summary>Opcode 0x021, operands: <c>RnFn</c>.</summary>
        RegFlagF = 0x021,
        /// <summary>Opcode 0x022, operands: <c>U4</c>.</summary>
        ResSurfFront = 0x022,
        /// <summary>Opcode 0x023, operands: <c>U4</c>.</summary>
        ResSurfFoot = 0x023,
        /// <summary>Opcode 0x024, operands: <c>FnU1</c>.</summary>
        FlagSet = 0x024,
        /// <summary>Opcode 0x025, operands: <c>FnU1U2</c>.</summary>
        FlagSetMB = 0x025,
        /// <summary>Opcode 0x026, operands: <c>FnF4</c>.</summary>
        FlagSetF = 0x026,
        /// <summary>Opcode 0x027, operands: <c>FnU1</c>.</summary>
        SetEnemyFlag = 0x027,
        /// <summary>Opcode 0x028, operands: <c>Fn</c>.</summary>
        GetEnemyFlag = 0x028,
        /// <summary>Opcode 0x029, operands: <c>FnU1</c>.</summary>
        SetActFlag = 0x029,
        /// <summary>Opcode 0x02A, operands: <c>Fn</c>.</summary>
        ActFlagCheck = 0x02A,
        /// <summary>Opcode 0x02B, operands: <c>FnU1</c>.</summary>
        SetEffectFlag = 0x02B,
        /// <summary>Opcode 0x02C, operands: <c>FnU1</c>.</summary>
        SetEffectFlag2 = 0x02C,
        /// <summary>Opcode 0x02D, operands: <c>FnU1</c>.</summary>
        SetBGMFlag = 0x02D,
        /// <summary>Opcode 0x02E, operands: <c>Fn</c>.</summary>
        GetBGMFlag = 0x02E,
        /// <summary>Opcode 0x02F, operands: <c>U1U1</c>.</summary>
        SetLocalFlag = 0x02F,
        /// <summary>Opcode 0x030, operands: <c>U1</c>.</summary>
        GetLocalFlag = 0x030,
        /// <summary>Opcode 0x031, operands: <c>U1U1</c>.</summary>
        mes = 0x031,
        /// <summary>Opcode 0x032, operands: <c>U1U1</c>.</summary>
        mesSel = 0x032,
        /// <summary>Opcode 0x033, operands: <c>U1U1</c>.</summary>
        mes_common = 0x033,
        /// <summary>Opcode 0x034, operands: <c>U1U1U2</c>.</summary>
        mesSE = 0x034,
        /// <summary>Opcode 0x035, operands: <c>U1U1U2</c>.</summary>
        mes_commonSE = 0x035,
        /// <summary>Opcode 0x036, operands: <c>(none)</c>.</summary>
        nomes = 0x036,
        /// <summary>Opcode 0x037, operands: <c>(none)</c>.</summary>
        nomesEnd = 0x037,
        /// <summary>Opcode 0x038, operands: <c>U2U1U2U2</c>.</summary>
        door = 0x038,
        /// <summary>Opcode 0x039, operands: <c>U2U1U2U2U2</c>.</summary>
        door_camera = 0x039,
        /// <summary>Opcode 0x03A, operands: <c>U1</c>.</summary>
        rumble = 0x03A,
        /// <summary>Opcode 0x03B, operands: <c>(none)</c>.</summary>
        rumb_stop = 0x03B,
        /// <summary>Opcode 0x03C, operands: <c>U2S2</c>.</summary>
        item_get = 0x03C,
        /// <summary>Opcode 0x03D, operands: <c>U2</c>.</summary>
        item_check = 0x03D,
        /// <summary>Opcode 0x03E, operands: <c>U2U2</c>.</summary>
        item_getcheck = 0x03E,
        /// <summary>Opcode 0x03F, operands: <c>U2S2</c>.</summary>
        item_sub = 0x03F,
        /// <summary>Opcode 0x040, operands: <c>U2</c>.</summary>
        key_check = 0x040,
        /// <summary>Opcode 0x041, operands: <c>U2</c>.</summary>
        SubItemJp = 0x041,
        /// <summary>Opcode 0x042, operands: <c>(none)</c>.</summary>
        SubItemRet = 0x042,
        /// <summary>Opcode 0x043, operands: <c>U2U2U2F4F4</c>.</summary>
        anim_set = 0x043,
        /// <summary>Opcode 0x044, operands: <c>U1U1U2U2F4F4</c>.</summary>
        anim_settype = 0x044,
        /// <summary>Opcode 0x045, operands: <c>U1U1U2U2F4F4</c>.</summary>
        anim_settype2 = 0x045,
        /// <summary>Opcode 0x046, operands: <c>U1U1U2U2F4</c>.</summary>
        anim_settypeend = 0x046,
        /// <summary>Opcode 0x047, operands: <c>U1U1S4U2U2F4F4</c>.</summary>
        anim_settypeoff = 0x047,
        /// <summary>Opcode 0x048, operands: <c>U1U1S4U2U2F4</c>.</summary>
        anim_settypeoffsetend = 0x048,
        /// <summary>Opcode 0x049, operands: <c>U1U1U2</c>.</summary>
        anim_checktype = 0x049,
        /// <summary>Opcode 0x04A, operands: <c>U2F4</c>.</summary>
        anim_speed = 0x04A,
        /// <summary>Opcode 0x04B, operands: <c>U4U1</c>.</summary>
        anim_WaitType = 0x04B,
        /// <summary>Opcode 0x04C, operands: <c>(none)</c>.</summary>
        anim_stop = 0x04C,
        /// <summary>Opcode 0x04D, operands: <c>(none)</c>.</summary>
        anim_continue = 0x04D,
        /// <summary>Opcode 0x04E, operands: <c>U1U1F4F4F4F4F4F4</c>.</summary>
        obj_move = 0x04E,
        /// <summary>Opcode 0x04F, operands: <c>U2</c>.</summary>
        se = 0x04F,
        /// <summary>Opcode 0x050, operands: <c>U2</c>.</summary>
        sewait = 0x050,
        /// <summary>Opcode 0x051, operands: <c>U1</c>.</summary>
        save_point = 0x051,
        /// <summary>Opcode 0x052, operands: <c>F4</c>.</summary>
        cinein = 0x052,
        /// <summary>Opcode 0x053, operands: <c>F4</c>.</summary>
        cinein2 = 0x053,
        /// <summary>Opcode 0x054, operands: <c>F4</c>.</summary>
        cineout = 0x054,
        /// <summary>Opcode 0x055, operands: <c>F4</c>.</summary>
        cineout2 = 0x055,
        /// <summary>Opcode 0x056, operands: <c>U1U1S2U2</c>.</summary>
        UpCutStart = 0x056,
        /// <summary>Opcode 0x057, operands: <c>U1</c>.</summary>
        UpCutEnd = 0x057,
        /// <summary>Opcode 0x058, operands: <c>U1</c>.</summary>
        UpCutProc = 0x058,
        /// <summary>Opcode 0x059, operands: <c>U2U2</c>.</summary>
        UpCutWorkSet = 0x059,
        /// <summary>Opcode 0x05A, operands: <c>U2</c>.</summary>
        ResUpCutWork = 0x05A,
        /// <summary>Opcode 0x05B, operands: <c>U2U2</c>.</summary>
        UpCutWorkAdd = 0x05B,
        /// <summary>Opcode 0x05C, operands: <c>RnU2</c>.</summary>
        UpCutWorkAddR = 0x05C,
        /// <summary>Opcode 0x05D, operands: <c>U2U2</c>.</summary>
        UpCutWorkSub = 0x05D,
        /// <summary>Opcode 0x05E, operands: <c>RnU2</c>.</summary>
        UpCutWorkSubR = 0x05E,
        /// <summary>Opcode 0x05F, operands: <c>U2U2U2U2</c>.</summary>
        UCWorkLim = 0x05F,
        /// <summary>Opcode 0x060, operands: <c>(none)</c>.</summary>
        UpCutEndWait = 0x060,
        /// <summary>Opcode 0x061, operands: <c>U2U1U2U2U1S2</c>.</summary>
        UpCutDoor = 0x061,
        /// <summary>Opcode 0x062, operands: <c>U2U1U2U2U1S2U2</c>.</summary>
        UpCutDoor_Camera = 0x062,
        /// <summary>Opcode 0x063, operands: <c>U2U2U2F4F4</c>.</summary>
        UpCutAnimSet = 0x063,
        /// <summary>Opcode 0x064, operands: <c>U2U2U2F4</c>.</summary>
        UpCutAnimSetEnd = 0x064,
        /// <summary>Opcode 0x065, operands: <c>U2F4</c>.</summary>
        UpCutAnimSpeed = 0x065,
        /// <summary>Opcode 0x066, operands: <c>(none)</c>.</summary>
        UpCutWaitOff = 0x066,
        /// <summary>Opcode 0x067, operands: <c>U1S2</c>.</summary>
        UpCutChange = 0x067,
        /// <summary>Opcode 0x068, operands: <c>U2U2F4F4F4</c>.</summary>
        UpCutObjSet = 0x068,
        /// <summary>Opcode 0x069, operands: <c>(none)</c>.</summary>
        UpCutObjPut = 0x069,
        /// <summary>Opcode 0x06A, operands: <c>S2S2S2S2</c>.</summary>
        UpCutObjPutChg = 0x06A,
        /// <summary>Opcode 0x06B, operands: <c>U2F4F4F4</c>.</summary>
        UpCutObjRot = 0x06B,
        /// <summary>Opcode 0x06C, operands: <c>U2</c>.</summary>
        UpCutModelClr = 0x06C,
        /// <summary>Opcode 0x06D, operands: <c>U2F4</c>.</summary>
        UpCutObjScale = 0x06D,
        /// <summary>Opcode 0x06E, operands: <c>U2U2</c>.</summary>
        UpCutObjInvisible = 0x06E,
        /// <summary>Opcode 0x06F, operands: <c>U2U2</c>.</summary>
        UpCutObjVisible = 0x06F,
        /// <summary>Opcode 0x070, operands: <c>(none)</c>.</summary>
        UpCutEffectLoad = 0x070,
        /// <summary>Opcode 0x071, operands: <c>U2U2</c>.</summary>
        UpCutEffectStart = 0x071,
        /// <summary>Opcode 0x072, operands: <c>U2</c>.</summary>
        UpCutEffectEnd = 0x072,
        /// <summary>Opcode 0x073, operands: <c>(none)</c>.</summary>
        Sub = 0x073,
        /// <summary>Opcode 0x074, operands: <c>U2S2</c>.</summary>
        Sub_ReadyGet = 0x074,
        /// <summary>Opcode 0x075, operands: <c>U2S2</c>.</summary>
        Sub_ReadyGetParam = 0x075,
        /// <summary>Opcode 0x076, operands: <c>(none)</c>.</summary>
        Sub_ReadySelect = 0x076,
        /// <summary>Opcode 0x077, operands: <c>(none)</c>.</summary>
        Sub_ReadyTemp = 0x077,
        /// <summary>Opcode 0x078, operands: <c>(none)</c>.</summary>
        Sub_GetResult = 0x078,
        /// <summary>Opcode 0x079, operands: <c>U2U2</c>.</summary>
        Sub_GetItem = 0x079,
        /// <summary>Opcode 0x07A, operands: <c>(none)</c>.</summary>
        SubCall = 0x07A,
        /// <summary>Opcode 0x07B, operands: <c>U1</c>.</summary>
        UpCutNoReload = 0x07B,
        /// <summary>Opcode 0x07C, operands: <c>U2</c>.</summary>
        SubItem = 0x07C,
        /// <summary>Opcode 0x07D, operands: <c>(none)</c>.</summary>
        CheckBgChange = 0x07D,
        /// <summary>Opcode 0x07E, operands: <c>(none)</c>.</summary>
        CharChange = 0x07E,
        /// <summary>Opcode 0x07F, operands: <c>(none)</c>.</summary>
        CharChangeNC = 0x07F,
        /// <summary>Opcode 0x080, operands: <c>(none)</c>.</summary>
        CharChange2 = 0x080,
        /// <summary>Opcode 0x081, operands: <c>(none)</c>.</summary>
        PlayerCheck = 0x081,
        /// <summary>Opcode 0x082, operands: <c>(none)</c>.</summary>
        SubCheck = 0x082,
        /// <summary>Opcode 0x083, operands: <c>(none)</c>.</summary>
        SubAreaCheck = 0x083,
        /// <summary>Opcode 0x084, operands: <c>(none)</c>.</summary>
        TraceOff = 0x084,
        /// <summary>Opcode 0x085, operands: <c>(none)</c>.</summary>
        TraceOn = 0x085,
        /// <summary>Opcode 0x086, operands: <c>(none)</c>.</summary>
        TraceCheck = 0x086,
        /// <summary>Opcode 0x087, operands: <c>U1</c>.</summary>
        CamChange = 0x087,
        /// <summary>Opcode 0x088, operands: <c>U1</c>.</summary>
        CamChange2 = 0x088,
        /// <summary>Opcode 0x089, operands: <c>U1</c>.</summary>
        CamChangeNS = 0x089,
        /// <summary>Opcode 0x08A, operands: <c>U2U2</c>.</summary>
        EventParamSet = 0x08A,
        /// <summary>Opcode 0x08B, operands: <c>F4</c>.</summary>
        FadeIn = 0x08B,
        /// <summary>Opcode 0x08C, operands: <c>F4</c>.</summary>
        FadeIn_Wait = 0x08C,
        /// <summary>Opcode 0x08D, operands: <c>F4</c>.</summary>
        FadeOut = 0x08D,
        /// <summary>Opcode 0x08E, operands: <c>F4</c>.</summary>
        FadeOut_Wait = 0x08E,
        /// <summary>Opcode 0x08F, operands: <c>U4</c>.</summary>
        FadeColor = 0x08F,
        /// <summary>Opcode 0x090, operands: <c>S4S4</c>.</summary>
        TimeAttack = 0x090,
        /// <summary>Opcode 0x091, operands: <c>(none)</c>.</summary>
        TimeAttackEnd = 0x091,
        /// <summary>Opcode 0x092, operands: <c>U2</c>.</summary>
        EventProc = 0x092,
        /// <summary>Opcode 0x093, operands: <c>U2</c>.</summary>
        EventProcWait = 0x093,
        /// <summary>Opcode 0x094, operands: <c>U4</c>.</summary>
        SubMove = 0x094,
        /// <summary>Opcode 0x095, operands: <c>U4U4U4U4</c>.</summary>
        CharPoint = 0x095,
        /// <summary>Opcode 0x096, operands: <c>U4F4</c>.</summary>
        CharPointY = 0x096,
        /// <summary>Opcode 0x097, operands: <c>U4F4</c>.</summary>
        CharAddY = 0x097,
        /// <summary>Opcode 0x098, operands: <c>U4F4F4F4F4</c>.</summary>
        ChPosSet = 0x098,
        /// <summary>Opcode 0x099, operands: <c>U4S4F4</c>.</summary>
        PlayerClimb = 0x099,
        /// <summary>Opcode 0x09A, operands: <c>U4S4F4F4F4F4</c>.</summary>
        PlayerClimb_Pos = 0x09A,
        /// <summary>Opcode 0x09B, operands: <c>S4</c>.</summary>
        PlayerEventStart = 0x09B,
        /// <summary>Opcode 0x09C, operands: <c>S4U1</c>.</summary>
        CamChangeArea = 0x09C,
        /// <summary>Opcode 0x09D, operands: <c>U4S4</c>.</summary>
        PlayerEquip = 0x09D,
        /// <summary>Opcode 0x09E, operands: <c>(none)</c>.</summary>
        PlayerPause = 0x09E,
        /// <summary>Opcode 0x09F, operands: <c>(none)</c>.</summary>
        PlayerContinue = 0x09F,
        /// <summary>Opcode 0x0A0, operands: <c>(none)</c>.</summary>
        CharPause = 0x0A0,
        /// <summary>Opcode 0x0A1, operands: <c>(none)</c>.</summary>
        CharContinue = 0x0A1,
        /// <summary>Opcode 0x0A2, operands: <c>(none)</c>.</summary>
        CheckCamera = 0x0A2,
        /// <summary>Opcode 0x0A3, operands: <c>(none)</c>.</summary>
        EventTrigPause = 0x0A3,
        /// <summary>Opcode 0x0A4, operands: <c>(none)</c>.</summary>
        EventTrigCont = 0x0A4,
        /// <summary>Opcode 0x0A5, operands: <c>(none)</c>.</summary>
        EventPhaseIn = 0x0A5,
        /// <summary>Opcode 0x0A6, operands: <c>(none)</c>.</summary>
        EventPhaseOut = 0x0A6,
        /// <summary>Opcode 0x0A7, operands: <c>U4U4U2U4F4</c>.</summary>
        Player_AnimSet = 0x0A7,
        /// <summary>Opcode 0x0A8, operands: <c>U4U4U2U4F4</c>.</summary>
        Player_AnimSet2 = 0x0A8,
        /// <summary>Opcode 0x0A9, operands: <c>U4</c>.</summary>
        Player_Reset = 0x0A9,
        /// <summary>Opcode 0x0AA, operands: <c>U4</c>.</summary>
        Player_Reset2 = 0x0AA,
        /// <summary>Opcode 0x0AB, operands: <c>U4F4</c>.</summary>
        Player_Anim_SetSpeed = 0x0AB,
        /// <summary>Opcode 0x0AC, operands: <c>U1</c>.</summary>
        SpcSoundVolSet = 0x0AC,
        /// <summary>Opcode 0x0AD, operands: <c>U4F4F4F4U2</c>.</summary>
        NeckRotation = 0x0AD,
        /// <summary>Opcode 0x0AE, operands: <c>U4U1U1S2</c>.</summary>
        PlayerAddChild = 0x0AE,
        /// <summary>Opcode 0x0AF, operands: <c>U1U1U1U1S2</c>.</summary>
        ObjectAddChild = 0x0AF,
        /// <summary>Opcode 0x0B0, operands: <c>U4U1U1S2</c>.</summary>
        ClimbAddChild = 0x0B0,
        /// <summary>Opcode 0x0B1, operands: <c>U4</c>.</summary>
        EnemyDeath = 0x0B1,
        /// <summary>Opcode 0x0B2, operands: <c>U1U1</c>.</summary>
        EnemyDeathTypeAll = 0x0B2,
        /// <summary>Opcode 0x0B3, operands: <c>(none)</c>.</summary>
        GoReset = 0x0B3,
        /// <summary>Opcode 0x0B4, operands: <c>(none)</c>.</summary>
        ComingSoon = 0x0B4,
        /// <summary>Opcode 0x0B5, operands: <c>U2</c>.</summary>
        FadeDispOrder = 0x0B5,
        /// <summary>Opcode 0x0B6, operands: <c>U4U4</c>.</summary>
        NotOnSomeBody = 0x0B6,
        /// <summary>Opcode 0x0B7, operands: <c>U2U1</c>.</summary>
        PlayMovie = 0x0B7,
        /// <summary>Opcode 0x0B8, operands: <c>U4</c>.</summary>
        BGMStop = 0x0B8,
        /// <summary>Opcode 0x0B9, operands: <c>U4U4</c>.</summary>
        InRoomCheck = 0x0B9,
        /// <summary>Opcode 0x0BA, operands: <c>U4</c>.</summary>
        NotOnSomebody = 0x0BA,
        /// <summary>Opcode 0x0BB, operands: <c>S4</c>.</summary>
        DmyDemoStart = 0x0BB,
        /// <summary>Opcode 0x0BC, operands: <c>U2</c>.</summary>
        FenceRot = 0x0BC,
        /// <summary>Opcode 0x0BD, operands: <c>U2</c>.</summary>
        SePush = 0x0BD,
        /// <summary>Opcode 0x0BE, operands: <c>(none)</c>.</summary>
        SePop = 0x0BE,
        /// <summary>Opcode 0x0BF, operands: <c>U2U2F4F4F4F4F4F4</c>.</summary>
        ItemPut = 0x0BF,
        /// <summary>Opcode 0x0C0, operands: <c>U4S4S4</c>.</summary>
        GameOver = 0x0C0,
        /// <summary>Opcode 0x0C1, operands: <c>U4F4F4</c>.</summary>
        YPosCheck = 0x0C1,
        /// <summary>Opcode 0x0C2, operands: <c>U4</c>.</summary>
        ObjInvisible = 0x0C2,
        /// <summary>Opcode 0x0C3, operands: <c>U4</c>.</summary>
        ObjVisible = 0x0C3,
        /// <summary>Opcode 0x0C4, operands: <c>U1U1</c>.</summary>
        ObjInvisibleType = 0x0C4,
        /// <summary>Opcode 0x0C5, operands: <c>U1U1</c>.</summary>
        ObjVisibleType = 0x0C5,
        /// <summary>Opcode 0x0C6, operands: <c>U1U1U4</c>.</summary>
        ObjInvisibleTypeNo = 0x0C6,
        /// <summary>Opcode 0x0C7, operands: <c>U1U1U4</c>.</summary>
        ObjVisibleTypeNo = 0x0C7,
        /// <summary>Opcode 0x0C8, operands: <c>(none)</c>.</summary>
        MTHPPause = 0x0C8,
        /// <summary>Opcode 0x0C9, operands: <c>(none)</c>.</summary>
        MTHPContinue = 0x0C9,
        /// <summary>Opcode 0x0CA, operands: <c>S2</c>.</summary>
        TimerSet = 0x0CA,
        /// <summary>Opcode 0x0CB, operands: <c>(none)</c>.</summary>
        scene_disp_off = 0x0CB,
        /// <summary>Opcode 0x0CC, operands: <c>(none)</c>.</summary>
        scene_disp_on = 0x0CC,
        /// <summary>Opcode 0x0CD, operands: <c>U2U1U2U2</c>.</summary>
        door_no_fade_out = 0x0CD,
        /// <summary>Opcode 0x0CE, operands: <c>(none)</c>.</summary>
        SubDelete = 0x0CE,
        /// <summary>Opcode 0x0CF, operands: <c>Fn</c>.</summary>
        GetEffectFlag = 0x0CF,
        /// <summary>Opcode 0x0D0, operands: <c>(none)</c>.</summary>
        CamChkTypeReset = 0x0D0,
        /// <summary>Opcode 0x0D1, operands: <c>U4F4F4F4</c>.</summary>
        CorrectPos = 0x0D1,
        /// <summary>Opcode 0x0D2, operands: <c>U4U4</c>.</summary>
        OnCameraBit = 0x0D2,
        /// <summary>Opcode 0x0D3, operands: <c>(none)</c>.</summary>
        SceneCheck = 0x0D3,
        /// <summary>Opcode 0x0D4, operands: <c>U2U2F4F4F4F4</c>.</summary>
        ObjPosSet = 0x0D4,
        /// <summary>Opcode 0x0D5, operands: <c>U1U1</c>.</summary>
        mes_blend = 0x0D5,
        /// <summary>Opcode 0x0D6, operands: <c>U1U1F4F4F4</c>.</summary>
        obj_rotate = 0x0D6,
        /// <summary>Opcode 0x0D7, operands: <c>U2F4F4F4</c>.</summary>
        UpCutSetkirari = 0x0D7,
        /// <summary>Opcode 0x0D8, operands: <c>U4U2</c>.</summary>
        ResSurfFootType = 0x0D8,
        /// <summary>Opcode 0x0D9, operands: <c>U2U2</c>.</summary>
        seloop = 0x0D9,
        /// <summary>Opcode 0x0DA, operands: <c>U2U2</c>.</summary>
        seloopstop = 0x0DA,
        /// <summary>Opcode 0x0DB, operands: <c>U2U2</c>.</summary>
        seloopcheck = 0x0DB,
        /// <summary>Opcode 0x0DC, operands: <c>FnU1</c>.</summary>
        GetEffectFlagMB = 0x0DC,
        /// <summary>Opcode 0x0DD, operands: <c>U4</c>.</summary>
        EventExec = 0x0DD,
        /// <summary>Opcode 0x0DE, operands: <c>U4</c>.</summary>
        PlayBGMSE = 0x0DE,
        /// <summary>Opcode 0x0DF, operands: <c>(none)</c>.</summary>
        StopBGMSE = 0x0DF,
        /// <summary>Opcode 0x0E0, operands: <c>U4</c>.</summary>
        DiskChange = 0x0E0,
        /// <summary>Opcode 0x0E1, operands: <c>FnU1</c>.</summary>
        SetDisplayFlag = 0x0E1,
        /// <summary>Opcode 0x0E2, operands: <c>U4U4</c>.</summary>
        Demo_EntryPos = 0x0E2,
        /// <summary>Opcode 0x0E3, operands: <c>S2</c>.</summary>
        Demo_Start = 0x0E3,
        /// <summary>Opcode 0x0E4, operands: <c>(none)</c>.</summary>
        SoundLoad = 0x0E4,
        /// <summary>Opcode 0x0E5, operands: <c>U1</c>.</summary>
        UpCutEndDoff = 0x0E5,
        /// <summary>Opcode 0x0E6, operands: <c>U4</c>.</summary>
        PlayerDisp = 0x0E6,
        /// <summary>Opcode 0x0E7, operands: <c>U4</c>.</summary>
        PlayerAnimPause = 0x0E7,
        /// <summary>Opcode 0x0E8, operands: <c>FnU1U1U1U1</c>.</summary>
        SetEffectColor = 0x0E8,
        /// <summary>Opcode 0x0E9, operands: <c>U1</c>.</summary>
        AfterDemo = 0x0E9,
        /// <summary>Opcode 0x0EA, operands: <c>U1</c>.</summary>
        UpCutEnd_unreset = 0x0EA,
        /// <summary>Opcode 0x0EB, operands: <c>(none)</c>.</summary>
        ChgSubCamera = 0x0EB,
        /// <summary>Opcode 0x0EC, operands: <c>F4</c>.</summary>
        AfterDemo2 = 0x0EC,
        /// <summary>Opcode 0x0ED, operands: <c>(none)</c>.</summary>
        OmakeEnd = 0x0ED,
        /// <summary>Opcode 0x0EE, operands: <c>U4</c>.</summary>
        GetCostume = 0x0EE,
        /// <summary>Opcode 0x0EF, operands: <c>U4U1</c>.</summary>
        SetCostume = 0x0EF,
        /// <summary>Opcode 0x0F0, operands: <c>U4</c>.</summary>
        ChangeCostume = 0x0F0,
        /// <summary>Opcode 0x0F1, operands: <c>U2U2S4F4F4F4F4</c>.</summary>
        ObjPosSetOff = 0x0F1,
        /// <summary>Opcode 0x0F2, operands: <c>(none)</c>.</summary>
        BgSePause = 0x0F2,
        /// <summary>Opcode 0x0F3, operands: <c>U1</c>.</summary>
        BgSeContinue = 0x0F3,
        /// <summary>Opcode 0x0F4, operands: <c>U2</c>.</summary>
        FenceRotCheck = 0x0F4,
        /// <summary>Opcode 0x0F5, operands: <c>U4U2</c>.</summary>
        player_check_animno = 0x0F5,
        /// <summary>Opcode 0x0F6, operands: <c>U4F4S4</c>.</summary>
        PlayerDamage = 0x0F6,
        /// <summary>Opcode 0x0F7, operands: <c>(none)</c>.</summary>
        EnablePad = 0x0F7,
        /// <summary>Opcode 0x0F8, operands: <c>(none)</c>.</summary>
        DisablePad = 0x0F8,
        /// <summary>Opcode 0x0F9, operands: <c>(none)</c>.</summary>
        mesEnd = 0x0F9,
        /// <summary>Opcode 0x0FA, operands: <c>U2U2</c>.</summary>
        wait_cancel = 0x0FA,
        /// <summary>Opcode 0x0FB, operands: <c>(none)</c>.</summary>
        SE_StopAll = 0x0FB,
        /// <summary>Opcode 0x0FC, operands: <c>U4</c>.</summary>
        NotOnBoth = 0x0FC,
        /// <summary>Opcode 0x0FD, operands: <c>(none)</c>.</summary>
        FenceInit = 0x0FD,
        /// <summary>Opcode 0x0FE, operands: <c>(none)</c>.</summary>
        RumbleStop = 0x0FE,
        /// <summary>Opcode 0x0FF, operands: <c>(none)</c>.</summary>
        OmakeStart = 0x0FF,
        /// <summary>Opcode 0x100, operands: <c>F4</c>.</summary>
        cineinW = 0x100,
        /// <summary>Opcode 0x101, operands: <c>F4</c>.</summary>
        cineoutW = 0x101,
        /// <summary>Opcode 0x102, operands: <c>U4F4F4</c>.</summary>
        ObjAddY = 0x102,
        /// <summary>Opcode 0x103, operands: <c>(none)</c>.</summary>
        SceneCheck2 = 0x103,
        /// <summary>Opcode 0x104, operands: <c>U2U1</c>.</summary>
        seloop_volume = 0x104,
        /// <summary>Opcode 0x105, operands: <c>U4</c>.</summary>
        ResetAccessary = 0x105,
        /// <summary>Opcode 0x106, operands: <c>(none)</c>.</summary>
        AllObjInvisible = 0x106,
        /// <summary>Opcode 0x107, operands: <c>(none)</c>.</summary>
        AllObjVisible = 0x107,
        /// <summary>Opcode 0x108, operands: <c>(none)</c>.</summary>
        CutChangePause = 0x108,
        /// <summary>Opcode 0x109, operands: <c>(none)</c>.</summary>
        CutChangeContinue = 0x109,
        /// <summary>Opcode 0x10A, operands: <c>U4</c>.</summary>
        DispWeapon = 0x10A,
        /// <summary>Opcode 0x10B, operands: <c>U4</c>.</summary>
        HideWeapon = 0x10B,
        /// <summary>Opcode 0x10C, operands: <c>U4</c>.</summary>
        AllAreaObjInvisible = 0x10C,
        /// <summary>Opcode 0x10D, operands: <c>U4</c>.</summary>
        AllAreaObjVisible = 0x10D,
        /// <summary>Opcode 0x10E, operands: <c>F4</c>.</summary>
        AfterDemoNC = 0x10E,
        /// <summary>Opcode 0x10F, operands: <c>U1U1</c>.</summary>
        ObjDeleteType = 0x10F,
        /// <summary>Opcode 0x110, operands: <c>(none)</c>.</summary>
        SubItemRet2 = 0x110,
        /// <summary>Opcode 0x111, operands: <c>U4</c>.</summary>
        EventCamCheck = 0x111,
        /// <summary>Opcode 0x112, operands: <c>(none)</c>.</summary>
        SceneEvalPause = 0x112,
        /// <summary>Opcode 0x113, operands: <c>(none)</c>.</summary>
        SceneEvalContinue = 0x113,
        /// <summary>Opcode 0x114, operands: <c>U4F4F4F4</c>.</summary>
        CorrectPos2 = 0x114,
        /// <summary>Opcode 0x115, operands: <c>(none)</c>.</summary>
        ControlPause = 0x115,
        /// <summary>Opcode 0x116, operands: <c>(none)</c>.</summary>
        ControlContinue = 0x116,
        /// <summary>Opcode 0x117, operands: <c>U4</c>.</summary>
        PlayerMutekiSet = 0x117,
        /// <summary>Opcode 0x118, operands: <c>U4</c>.</summary>
        PlayerMutekiReset = 0x118,
        /// <summary>Opcode 0x119, operands: <c>U4</c>.</summary>
        MemoryWeapon = 0x119,
        /// <summary>Opcode 0x11A, operands: <c>U4</c>.</summary>
        CompWeapon = 0x11A,
        /// <summary>Opcode 0x11B, operands: <c>(none)</c>.</summary>
        Alone = 0x11B,
        /// <summary>Opcode 0x11C, operands: <c>(none)</c>.</summary>
        ForceBGMCall = 0x11C,
        /// <summary>Opcode 0x11D, operands: <c>(none)</c>.</summary>
        PlayerPause2 = 0x11D,
        /// <summary>Opcode 0x11E, operands: <c>(none)</c>.</summary>
        PlayerContinue2 = 0x11E,
        /// <summary>Opcode 0x11F, operands: <c>(none)</c>.</summary>
        anim_stop2 = 0x11F,
        /// <summary>Opcode 0x120, operands: <c>(none)</c>.</summary>
        anim_continue2 = 0x120,
        /// <summary>Opcode 0x121, operands: <c>(none)</c>.</summary>
        SubPause = 0x121,
        /// <summary>Opcode 0x122, operands: <c>(none)</c>.</summary>
        SubContinue = 0x122,
        /// <summary>Opcode 0x123, operands: <c>(none)</c>.</summary>
        anim_stopSub = 0x123,
        /// <summary>Opcode 0x124, operands: <c>(none)</c>.</summary>
        anim_continueSub = 0x124,
        /// <summary>Opcode 0x125, operands: <c>(none)</c>.</summary>
        eff_prog = 0x125,
        /// <summary>Opcode 0x126, operands: <c>U4</c>.</summary>
        ResSurfFootFront = 0x126,
        /// <summary>Opcode 0x127, operands: <c>(none)</c>.</summary>
        anim_stopSub2 = 0x127,
        /// <summary>Opcode 0x128, operands: <c>(none)</c>.</summary>
        anim_continueSub2 = 0x128,
        /// <summary>Opcode 0x129, operands: <c>(none)</c>.</summary>
        EnvBgmSet = 0x129,
        /// <summary>Opcode 0x12A, operands: <c>(none)</c>.</summary>
        DeathCheck = 0x12A,
        /// <summary>Opcode 0x12B, operands: <c>(none)</c>.</summary>
        DoorCancel = 0x12B,
        /// <summary>Opcode 0x12C, operands: <c>S4</c>.</summary>
        ChunkCheck = 0x12C,
        /// <summary>Opcode 0x12D, operands: <c>U4</c>.</summary>
        RequestAchievement = 0x12D,
        /// <summary>Opcode 0x12E, operands: <c>S4U4U4F4</c>.</summary>
        mes_dialog = 0x12E,
        /// <summary>Opcode 0x12F, operands: <c>U1</c>.</summary>
        PlayMovieOldBG = 0x12F,
        /// <summary>Opcode 0x130, operands: <c>U4</c>.</summary>
        UseKey = 0x130,
        /// <summary>Opcode 0x131, operands: <c>U1</c>.</summary>
        InvalidStartPause = 0x131,
        /// <summary>Opcode 0x132, operands: <c>(none)</c>.</summary>
        ShowNotInstalled = 0x132,
        /// <summary>Opcode 0x133, operands: <c>(none)</c>.</summary>
        ReleaseScrManagerResouce = 0x133,
        /// <summary>Opcode 0x134, operands: <c>(none)</c>.</summary>
        StartCutChangeFilter = 0x134,
        /// <summary>Opcode 0x135, operands: <c>U1</c>.</summary>
        NoChangeCutChangeFilter = 0x135,
        /// <summary>Opcode 0x136, operands: <c>(none)</c>.</summary>
        EndCutChangeFilter = 0x136,
        /// <summary>Opcode 0x137, operands: <c>(none)</c>.</summary>
        CheckBgChange2 = 0x137,
        /// <summary>Opcode 0x138, operands: <c>F4</c>.</summary>
        SetDeltaTimer = 0x138,
        /// <summary>Opcode 0x139, operands: <c>F4</c>.</summary>
        CheckDeltaTimer = 0x139,
    }
}
