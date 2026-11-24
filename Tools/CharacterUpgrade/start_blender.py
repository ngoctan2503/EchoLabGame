"""Start the project-local Blender MCP addon (loopback only, no telemetry)."""
import os
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
os.environ['DISABLE_TELEMETRY'] = 'true'
sys.path.insert(0, str(ROOT / 'Library/Tooling/BlenderScripts/addons'))
import blender_mcp
blender_mcp.register()
import bpy
server = blender_mcp.BlenderMCPServer(host='127.0.0.1', port=9876)
bpy.types.blendermcp_server = server
server.start()
if not server.running:
    raise RuntimeError('Blender MCP did not start. Check whether another Blender already owns port 9876.')
print('ECHO LAB: Blender MCP listening on 127.0.0.1:9876', flush=True)

