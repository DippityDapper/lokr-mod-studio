#!/usr/bin/env python3
"""Disassembles the Steam game's compiled shaders (Direct3D 11 programs) into readable D3D assembly.

The game ships its shaders only as compiled programs. AssetStudioModCLI exports each shader's pass state and keyword
variants as text (`-m export`) and its serialized object (`-m exportRaw`); this cuts every DXBC program out of the raw
object's LZ4 blob and disassembles it with Wine's own d3dcompiler_47 (D3DDisassemble, vkd3d-shader inside), called from a
small helper built with winegcc. Wine runs in a throwaway prefix with no display and no sound.

Unity strips the programs' constant names; the order of constants is Unity's ($Globals cb0, then UnityPerDraw with
unity_ObjectToWorld at [0..3] and UnityPerFrame with unity_MatrixVP at [17..20]), and the names and byte offsets of a
program's constants sit as length-prefixed strings in the blob after it (`strings` on the blob shows them).

Usage: tools/disassemble-shaders.py SOURCE [--out DIR] [--name TEXT]
  SOURCE   the game's data folder (legends_Data), one asset bundle, or one .assets file
  --out    where to write (default test-output/shader-disassembly): <file>/<shader>/NN_vs|ps.dxbc and .asm, and
           export/ with AssetStudio's text export (pass state, keywords; programs are listed in blob order)
  --name   only shaders whose name contains TEXT
Needs: AssetStudioModCLI (ASSETSTUDIO, default the archived copy), dotnet, wine and winegcc.
"""
import argparse
import os
import shutil
import struct
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETSTUDIO = os.environ.get('ASSETSTUDIO', os.path.join(os.path.dirname(ROOT), 'archive/lokr-modding/AssetStudioModCLI/AssetStudioModCLI_net9_linux64/AssetStudioModCLI'))
HELPER = r'''
#define COBJMACROS
#include <windows.h>
#include <d3dcompiler.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
typedef HRESULT (WINAPI *disassemble_t)(const void *, SIZE_T, UINT, const char *, ID3DBlob **);
int main(int argc, char **argv)
{
    disassemble_t disassemble = (disassemble_t)GetProcAddress(LoadLibraryA("d3dcompiler_47.dll"), "D3DDisassemble");
    FILE *list = fopen(argv[1], "r");
    char in[4096], out[4096];
    if (!disassemble || !list) return 1;
    while (fgets(in, sizeof in, list) && fgets(out, sizeof out, list))
    {
        FILE *f, *o;
        long size;
        void *code;
        ID3DBlob *text = NULL;
        in[strcspn(in, "\r\n")] = 0;
        out[strcspn(out, "\r\n")] = 0;
        if (!(f = fopen(in, "rb"))) continue;
        fseek(f, 0, SEEK_END); size = ftell(f); fseek(f, 0, SEEK_SET);
        code = malloc(size); fread(code, 1, size, f); fclose(f);
        if (SUCCEEDED(disassemble(code, size, 0, NULL, &text)) && text && (o = fopen(out, "wb")))
        {
            fwrite(text->lpVtbl->GetBufferPointer(text), 1, text->lpVtbl->GetBufferSize(text), o);
            fclose(o);
            text->lpVtbl->Release(text);
        }
        free(code);
    }
    return 0;
}
'''


def lz4_block(src, limit):
    """Decodes one LZ4 block, refusing anything malformed or larger than limit."""
    dst = bytearray()
    i, n = 0, len(src)
    while i < n:
        token = src[i]; i += 1
        literal = token >> 4
        if literal == 15:
            while True:
                b = src[i]; i += 1
                literal += b
                if b != 255:
                    break
        if i + literal > n:
            raise ValueError('literal')
        dst += src[i:i + literal]; i += literal
        if i >= n:
            break
        offset = src[i] | (src[i + 1] << 8); i += 2
        if offset == 0 or offset > len(dst):
            raise ValueError('offset')
        match = token & 15
        if match == 15:
            while True:
                b = src[i]; i += 1
                match += b
                if b != 255:
                    break
        match += 4
        start = len(dst) - offset
        for k in range(match):
            dst.append(dst[start + k])
        if len(dst) > limit:
            raise ValueError('size')
    return bytes(dst)


def blobs(data):
    """Every length-prefixed LZ4 block in a raw Shader object that decodes to something holding DXBC programs."""
    found = []
    for i in range(0, len(data) - 8, 4):
        n = struct.unpack_from('<I', data, i)[0]
        if n < 32 or i + 4 + n > len(data):
            continue
        try:
            decoded = lz4_block(data[i + 4:i + 4 + n], 64 * 1024 * 1024)
        except (ValueError, IndexError):
            continue
        if b'DXBC' in decoded:
            found.append(decoded)
    return found


def programs(blob):
    """The DXBC containers in a decoded blob, in order, each with its stage (vs, ps, gs)."""
    result, p = [], 0
    while True:
        p = blob.find(b'DXBC', p)
        if p < 0:
            return result
        size = struct.unpack_from('<I', blob, p + 24)[0]
        if not 32 < size <= len(blob) - p:
            p += 4
            continue
        code = blob[p:p + size]
        stage = '?'
        for k in range(struct.unpack_from('<I', code, 28)[0]):
            chunk = struct.unpack_from('<I', code, 32 + 4 * k)[0]
            if code[chunk:chunk + 4] in (b'SHDR', b'SHEX'):
                stage = {0: 'ps', 1: 'vs', 2: 'gs'}.get(struct.unpack_from('<I', code, chunk + 8)[0] >> 16, '?')
        result.append((stage, code))
        p += size


def assetstudio(source, out, mode, name):
    """Runs AssetStudioModCLI on the shaders of source."""
    args = [ASSETSTUDIO, source, '-m', mode, '-t', 'shader', '-g', 'fileName', '-f', 'assetName_pathID', '-o', out, '--log-level', 'warning']
    if name:
        args += ['--filter-by-name', name]
    env = dict(os.environ, DOTNET_ROLL_FORWARD='LatestMajor', DOTNET_SYSTEM_GLOBALIZATION_INVARIANT='0')
    subprocess.run(args, env=env, stdout=subprocess.DEVNULL, check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument('source')
    parser.add_argument('--out', default=os.path.join(ROOT, 'test-output', 'shader-disassembly'))
    parser.add_argument('--name', default='')
    a = parser.parse_args()
    os.makedirs(a.out, exist_ok=True)
    work = tempfile.mkdtemp(prefix='shader-disassembly-')
    try:
        assetstudio(a.source, os.path.join(a.out, 'export'), 'export', a.name)
        raw = os.path.join(work, 'raw')
        assetstudio(a.source, raw, 'exportRaw', a.name)
        pairs = []
        for folder, _, files in os.walk(raw):
            for f in sorted(files):
                if not f.endswith('.dat'):
                    continue
                group = os.path.relpath(folder, raw).split(os.sep)[0]
                target = os.path.join(a.out, group, f[:-4])
                os.makedirs(target, exist_ok=True)
                k = 0
                for blob in blobs(open(os.path.join(folder, f), 'rb').read()):
                    for stage, code in programs(blob):
                        path = os.path.join(target, '%02d_%s' % (k, stage))
                        open(path + '.dxbc', 'wb').write(code)
                        pairs.append((path + '.dxbc', path + '.asm'))
                        k += 1
        source = os.path.join(work, 'disassemble.c')
        open(source, 'w').write(HELPER)
        helper = os.path.join(work, 'disassemble.exe')
        subprocess.run(['winegcc', '-b', 'x86_64-windows', '-o', helper, source], check=True)
        listing = os.path.join(work, 'list.txt')
        with open(listing, 'w') as f:
            for dxbc, asm in pairs:
                f.write('Z:' + dxbc.replace('/', '\\') + '\n' + 'Z:' + asm.replace('/', '\\') + '\n')
        env = {k: v for k, v in os.environ.items() if k not in ('DISPLAY', 'WAYLAND_DISPLAY')}
        env.update(WINEPREFIX=os.path.join(work, 'prefix'), WINEDEBUG='-all', WINEDLLOVERRIDES='mscoree,mshtml=;winealsa.drv,winepulse.drv,wineoss.drv=d')
        subprocess.run(['wine', helper, 'Z:' + listing.replace('/', '\\')], env=env, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        subprocess.run(['wineserver', '-k'], env=env, stderr=subprocess.DEVNULL)
        done = sum(os.path.exists(asm) for _, asm in pairs)
        print('programs: %d, disassembled: %d, in %s' % (len(pairs), done, a.out))
        return 0 if pairs and done == len(pairs) else 1
    finally:
        shutil.rmtree(work, ignore_errors=True)


if __name__ == '__main__':
    sys.exit(main())
