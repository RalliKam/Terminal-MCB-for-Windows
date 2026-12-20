; Terminal MBC for Windows - MBCFILE.COM for Z80 CP/M 2.2 and 3
; Assemble with pyz80 --obj=bin/MBCFILE.COM cpm/MBCFILE.asm
; BDOS only. Wire fields and CRC are hex encoded, no binary console control bytes.
        org 256
bdos:   equ 5
        ld sp,stacktop
        ld c,12
        call bdos
        ld (version),a
        cp 0x30
        jr c,oldos
        ld c,45             ; return disk errors on CP/M 3
        ld e,255
        call bdos
oldos:  ld c,25
        call bdos
        ld (origdrv),a
        ld c,32
        ld e,255
        call bdos
        ld (origusr),a
        ld de,dma
        ld c,26
        call bdos
        xor a
        ld (opened),a
        ld (linked),a
        ld (selected),a
        ld a,(version)
        cp 0x30
        jr c,showdrv
        ld a,51
        ld (osmajor),a
        ld a,(version)
        and 15
        add a,48
        ld (osminor),a
showdrv:
        ld a,(origdrv)
        add a,65
        ld (drivechar),a
        ld a,(origusr)
        cp 10
        jr c,showusr
        sub 10
        ld hl,usertens
        ld (hl),49
showusr:
        add a,48
        ld (userchar),a
        ld de,banner
        ld c,9
        call bdos
idle:   ld sp,stacktop
        call getchar
        cp 58               ; :
        jr nz,idle
begin:  ld hl,request
        ld b,0
readhi: call getchar
        cp 58
        jr z,begin
        cp 33               ; !
        jr z,validate
        call nibble
        rlca
        rlca
        rlca
        rlca
        ld d,a
        call getchar
        cp 58
        jr z,begin
        call nibble
        or d
        ld (hl),a
        inc hl
        inc b
        ld a,b
        cp 37
        jr c,readhi
        jp idle
nibble: sub 48
        jp c,idle
        cp 10
        ret c
        sub 7
        cp 10
        jp c,idle
        cp 16
        jp nc,idle
        ret
getchar:
        push bc
        push de
        push hl
waitin: ld c,6
        ld e,255
        call bdos
        or a
        jr z,waitin
        cp 27
        jp z,escape
        pop hl
        pop de
        pop bc
        ret
validate:
        ld a,b
        cp 4
        jp c,idle
        sub 4
        ld (length),a
        ld hl,request
        ld de,0
        call crc
        ld a,d
        or e
        jp nz,idle
        ld a,(cmd)
        cp "H"
        jr z,newreq
        ld a,(linked)
        or a
        jp z,idle
        ld a,(reply)
        ld b,a
        ld a,(request)
        cp b
        jp z,replay          ; lost reply - never repeat a disk operation
        dec a
        cp b
        jp nz,idle
newreq: ld a,(request)
        ld (reply),a
        xor a
        ld (outlen),a
        call command
        ld (status),a
        ld a,(outlen)
        add a,2
        ld b,a
        ld hl,reply
        ld de,0
        call crc
        ld (hl),d
        inc hl
        ld (hl),e
replay: ld a,61              ; =
        call putchar
        ld a,(outlen)
        add a,4
        ld b,a
        ld hl,reply
txloop: ld a,(hl)
        rrca
        rrca
        rrca
        rrca
        call hexout
        ld a,(hl)
        call hexout
        inc hl
        djnz txloop
        ld a,33
        call putchar
        ld a,(cmd)
        cp "Q"
        jp nz,idle
        ; Only print after the final protocol acknowledgement.
        ld a,(length)
        cp 25
        jr nz,escape
        ld hl,args
        ld de,received
        call field
        ld de,sent
        call field
        ld de,deleted
        call field
        ld de,skipped
        call field
        ld de,errors
        call field
        ld de,summary
        jr quit
field:  ld bc,5
        ldir
        ret
escape: ld de,manual
quit:   ld sp,stacktop
        ld c,9
        call bdos
        call closefile
        ld a,(origusr)
        ld e,a
        ld c,32
        call bdos
        ld a,(origdrv)
        ld e,a
        ld c,14
        call bdos
        jp 0
hexout: and 15
        cp 10
        jr c,digit
        add a,7
digit:  add a,48
putchar:
        push bc
        push hl
        ld e,a
        ld c,6
        call bdos
        pop hl
        pop bc
        ret
; CRC-16/XMODEM, DE accumulator, B bytes at HL
crc:    ld a,(hl)
        inc hl
        xor d
        ld d,a
        ld c,8
bitlp:  sla e
        rl d
        jr nc,nopoly
        ld a,d
        xor 0x10
        ld d,a
        ld a,e
        xor 0x21
        ld e,a
nopoly: dec c
        jr nz,bitlp
        djnz crc
        ret
command:
        ld a,(cmd)
        cp "H"
        jp z,hello
        cp "Q"
        jp z,closefile
        cp "A"
        jp z,closefile
        cp "S"
        jp z,selectdisk
        ld a,(selected)
        or a
        jp z,stateerr
        ld a,(cmd)
        cp "F"
        jp z,finish
        cp "R"
        jp z,readrecord
        cp "P"
        jp z,putdata
        cp "K"
        jp z,checksum
        ld a,(opened)
        or a
        jp nz,stateerr
        ld a,(cmd)
        cp "L"
        jp z,list
        cp "N"
        jp z,nextent
        cp "G"
        jp z,slots
        cp "X"
        jp z,bulk
        cp "M"
        jp z,rename
        ld a,(length)
        cp 11
        jp nz,bad
        call setup
        jp c,bad
        ld a,(cmd)
        cp "O"
        jp z,openfile
        cp "W"
        jp z,create
        cp "D"
        jp z,erase
bad:    ld a,2
        ret
exists: ld a,3
        ret
missing: ld a,4
        ret
diskerr: ld a,5
        ret
denied: ld a,6
        ret
stateerr: ld a,7
        ret
eof:    ld a,1
        ret
hello:  call closefile
        xor a
        ld (selected),a
        inc a
        ld (linked),a
        ld hl,signature
        ld de,payload
        ld bc,7
        ldir
        ld a,7
result: ld (outlen),a
ok:     xor a
        ret

; Payload: zero-based drive and user. Return 24-bit free record count + BSH.
selectdisk:
        ld a,(opened)
        or a
        jp nz,stateerr
        ld a,(length)
        cp 2
        jp nz,bad
        ld a,(args)
        ld b,a
        ld a,(args+1)
        or b
        cp 16
        jp nc,bad
        xor a
        ld (selected),a
        ld e,b
        ld c,14
        call bdos
        ld c,25
        call bdos
        ld hl,args
        cp (hl)
        jp nz,diskerr
        ld a,(args+1)
        ld e,a
        ld c,32
        call bdos
        ld c,31
        call bdos
        ld a,h
        or l
        jp z,diskerr
        ld de,2
        add hl,de
        ld a,(hl)
        ld (payload+3),a
        push hl
        inc hl
        inc hl
        ld de,payload+4     ; EXM, DSM low, DSM high
        ld bc,3
        ldir
        pop hl
        ld a,(version)
        cp 0x30
        jr c,free22
        ld a,(args)
        ld e,a
        ld c,46
        call bdos
        cp 255
        jp z,diskerr
        ld hl,dma
        ld de,payload
        ld bc,3
        ldir
        jr selectedok
free22: inc hl
        inc hl
        inc hl
        ld e,(hl)           ; DPB + 5 = DSM
        inc hl
        ld d,(hl)
        inc de
        push de
        ld c,27
        call bdos
        pop bc
        ld de,0
        ld a,128
mapbit: push af
        and (hl)
        jr nz,inuse
        inc de
inuse:  pop af
        rrca
        jr nc,mapnext
        inc hl
mapnext: dec bc
        push af
        ld a,c
        or b
        jr z,mapend
        pop af
        jr mapbit
mapend: pop af
        ex de,hl
        ld a,(payload+3)
        ld b,a
        xor a
shiftfree: add hl,hl
        rla
        djnz shiftfree
        ld (payload),hl
        ld (payload+2),a
selectedok:
        ld a,1
        ld (selected),a
        ld a,7
        jp result

; Raw directory search includes unused entries and CP/M 3 metadata.
; Only E5h entries can be used to create new physical extents.
slots:  call clearfcb
        ld a,63
        ld (fcb),a
        ld hl,0
        ld (payload),hl
        ld c,17
slotlp: ld de,fcb
        call bdos
        cp 255
        jr z,slotend
        and 3
        rlca
        rlca
        rlca
        rlca
        rlca
        ld e,a
        ld d,0
        ld hl,dma
        add hl,de
        ld a,(hl)
        cp 229
        jr nz,slotnext
        ld hl,(payload)
        inc hl
        ld (payload),hl
slotnext:
        ld c,18
        jr slotlp
slotend:
        ld a,2
        jp result

; Include block numbers so sparse files never inflate reclaimed capacity.
list:   call clearfcb
        ld hl,fcb+1
        ld b,12
wild:   ld (hl),63
        inc hl
        djnz wild
        ld c,17
        jr search
nextent: ld c,18
search: ld de,fcb
        call bdos
        cp 255
        jp z,eof
        and 3
        rlca
        rlca
        rlca
        rlca
        rlca
        ld e,a
        ld d,0
        ld hl,dma
        add hl,de
        ld de,payload
        ld bc,32
        ldir
        ld a,32
        jp result

clearfcb:
        xor a
        ld hl,fcb
        ld (hl),a
        ld de,fcb+1
        ld bc,35
        ldir
        ret
; Exact 8+3 only, reject wildcard, path syntax or attribute bits even for
; malformed requests. On return HL points past the source, carry means invalid.
setup:  call clearfcb
        ld hl,args
        ld de,fcb+1
copyname:
        ld a,(hl)
        cp 32
        jr z,invalid
        ld b,11
namech: ld a,(hl)
        cp 32
        jr c,invalid
        cp 127
        jr nc,invalid
        cp 63
        jr z,invalid
        cp 42
        jr z,invalid
        cp 58
        jr z,invalid
        ld (de),a
        inc hl
        inc de
        djnz namech
        or a
        ret
invalid: scf
        ret
; Search before mutation. CP/M permits duplicate names on MAKE or rename.
find:   ld de,fcb
        ld c,17
        call bdos
        cp 255
        ret
create: call find
        jp nz,exists
        call setup
        ld de,fcb
        ld c,22
        call bdos
        cp 255
        jp z,diskerr
        ld a,2
        ld (opened),a
        xor a
        ld (part),a
        ret
; Check R/O and SYS before BDOS mutation, including on CP/M 2.2.
writable:
        call find
        jr z,notwritable
        and 3
        rlca
        rlca
        rlca
        rlca
        rlca
        ld e,a
        ld d,0
        ld hl,dma+9
        add hl,de
        ld a,(hl)
        inc hl
        or (hl)
        and 128
        ret z
        ld a,6
        scf
        ret
notwritable:
        ld a,4
        scf
        ret
; Bulk operations are always one exact filename with drive and user guards.
bulk:   ld a,(length)
        cp 13
        jp nz,bad
        ld c,25
        call bdos
        or a
        jp z,denied
        ld hl,args+11
        cp (hl)
        jp nz,denied
        ld e,255
        ld c,32
        call bdos
        ld hl,args+12
        cp (hl)
        jp nz,denied
        call setup
        jp c,bad
erase:  call writable
        ret c
        call setup
        ld de,fcb
        ld c,19
        call bdos
        cp 255
        jp z,denied
        jp ok
rename: ld a,(length)
        cp 22
        jp nz,bad
        call clearfcb
        ld hl,args+11
        ld de,fcb+1
        call copyname
        jp c,bad
        call find
        jp nz,exists
        call setup
        jp c,bad
        call writable
        ret c
        call setup
        ld de,fcb+17
        call copyname
        jp c,bad
        ld de,fcb
        ld c,23
        call bdos
        cp 255
        jp z,denied
        jp ok

openfile:
        call find
        jp z,missing
        call setup
        ld de,fcb
        ld c,15
        call bdos
        cp 255
        jp z,missing
        ld a,1
        ld (opened),a
        xor a
        ld (part),a
        ld hl,0
        ld (running),hl
        ret
getrecord:
        ld de,fcb
        ld c,20
        call bdos
        or a
        ret
readrecord:
        ld a,(opened)
        cp 1
        jp nz,stateerr
        call getrecord
        jr z,readdata
        cp 1
        jp z,eof
        jp diskerr
readdata:
        ld hl,dma
        ld de,payload
        ld bc,128
        ldir
        ld a,128
        jp result
; Hash at most 16 records per request. Return CRC big endian and record count.
checksum:
        ld a,(opened)
        cp 1
        jp nz,stateerr
        xor a
        ld (payload+2),a
hashlp: call getrecord
        jr z,hashdata
        cp 1
        jp nz,diskerr
        jr hashdone
hashdata:
        ld de,(running)
        ld hl,dma
        ld b,128
        call crc
        ld (running),de
        ld hl,payload+2
        inc (hl)
        ld a,(hl)
        cp 16
        jr c,hashlp
hashdone:
        ld de,(running)
        ld a,d
        ld (payload),a
        ld a,e
        ld (payload+1),a
        ld a,3
        jp result
; Eight 42-character requests per record keep each burst below 64 bytes.
putdata:
        ld a,(opened)
        cp 2
        jp nz,stateerr
        ld a,(length)
        cp 16
        jp nz,bad
        ld a,(part)
        ld e,a
        ld d,0
        ld hl,dma
        add hl,de
        ex de,hl
        ld hl,args
        ld bc,16
        ldir
        ld a,(part)
        add a,16
        and 127
        ld (part),a
        jp nz,ok
        ld de,fcb
        ld c,21
        call bdos
        or a
        jp nz,diskerr
        jp ok
finish: ld a,(part)
        or a
        jp nz,stateerr
closefile:
        ld a,(opened)
        or a
        ret z
        xor a
        ld (opened),a
        ld (part),a
        ld de,fcb
        ld c,16
        call bdos
        cp 255
        jp z,diskerr
        jp ok

banner: defb 13,10
        defm "+----------------------------------------------------------+"
        defb 13,10
        defm "|      MBCFILE 1.1  -  Terminal MBC for Windows             |"
        defb 13,10
        defm "+----------------------------------------------------------+"
        defb 13,10,13,10
        defm "  CP/M "
osmajor: defm "2."
osminor: defm "2"
        defm "    Drive "
drivechar: defm "A:    User "
usertens: defm " "
userchar: defm "0"
        defb 13,10,13,10
        defm "  Starting MBCFILE does not delete any files."
        defb 13,10
        defm "  WARNING - Replace clears the selected user area."
        defb 13,10
        defm "  Empty drive deletes files in ALL user areas."
        defb 13,10,13,10
        defm "  In Terminal MBC for Windows"
        defb 13,10
        defm "  1. Open Transfer > File manager."
        defb 13,10
        defm "  2. Select the destination drive and user area."
        defb 13,10
        defm "  3. Click Connect MBCFILE."
        defb 13,10,13,10
        defm "  Leave the SD card in place. Esc returns to CP/M."
        defb 13,10
        defm "  Ready - Waiting for connection ..."
        defb 13,10,36
summary: defb 13,10
        defm "  Connection closed - Transfer summary (Z80)"
        defb 13,10
        defm "  Files received   "
received: defm "     "
        defb 13,10
        defm "  Files sent       "
sent:   defm "     "
        defb 13,10
        defm "  Files deleted    "
deleted: defm "     "
        defb 13,10
        defm "  Files skipped    "
skipped: defm "     "
        defb 13,10
        defm "  Errors           "
errors: defm "     "
        defb 13,10
manual: defb 13,10
        defm "  Returning to CP/M ..."
        defb 13,10,36
signature: defm "MBC2"
version: defb 0
origdrv: defb 0
origusr: defb 0
opened: defb 0
selected: defb 0
linked: defb 0
part:   defb 0
running: defw 0
length: defb 0
outlen: defb 0
request: defb 0
cmd:    defb 0
args:   defs 34
reply:  defb 0
status: defb 0
payload: defs 130
fcb:    defs 36
dma:    defs 128
        defs 256
stacktop: equ $
