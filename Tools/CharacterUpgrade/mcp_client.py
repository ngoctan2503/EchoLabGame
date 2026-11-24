"""Send one request to the real Blender MCP server over MCP stdio."""
import asyncio
import json
import os
import sys
from pathlib import Path
from mcp import ClientSession, StdioServerParameters
from mcp.client.stdio import stdio_client

ROOT = Path(__file__).resolve().parents[2]

async def main():
    env = dict(os.environ, DISABLE_TELEMETRY='true', BLENDER_HOST='127.0.0.1',
               PYTHONIOENCODING='utf-8',
               UV_CACHE_DIR=str(ROOT / 'Library/Tooling/uv-cache'),
               UV_TOOL_DIR=str(ROOT / 'Library/Tooling/uv-tools'))
    params = StdioServerParameters(command=str(Path.home() / '.local/bin/uvx.exe'),
        args=['--offline', '--python', sys.executable, 'mcp-for-blender==2.3.1'], env=env)
    async with stdio_client(params) as (read, write):
        async with ClientSession(read, write) as session:
            await session.initialize()
            if len(sys.argv) < 2 or sys.argv[1] == 'tools':
                result = (await session.list_tools()).model_dump(mode='json')
            elif sys.argv[1] == 'exec':
                result = (await session.call_tool('execute_blender_code', {
                    'code': Path(sys.argv[2]).read_text(encoding='utf-8'),
                    'user_prompt': 'Implement the approved ECHO LAB hand, straight flashlight and technician character design.'
                })).model_dump(mode='json')
            else:
                result = (await session.call_tool(sys.argv[1], {})).model_dump(mode='json')
            output = json.dumps(result, ensure_ascii=False, indent=2)
            (ROOT / 'Library/Tooling/blender-last-response.json').write_text(output, encoding='utf-8')
            content = result.get('structuredContent', {}).get('result')
            if not content:
                content = '\n'.join(c.get('text','') for c in result.get('content',[]) if c.get('type') == 'text')
            print(str(content)[:10000])

if __name__ == '__main__':
    asyncio.run(main())
