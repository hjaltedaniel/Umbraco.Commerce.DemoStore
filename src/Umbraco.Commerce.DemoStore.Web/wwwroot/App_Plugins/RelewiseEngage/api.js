export async function read(path) {
    const response = await fetch('/umbraco/relewise-engage/' + path)
    if (!response.ok) throw new Error('Could not load Relewise data (' + response.status + ')')
    return response.json()
}
