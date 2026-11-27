
#include "Precomp.h"
#include "GLShaderManager.h"

void GLShaderManager::DeclareShader(int i, const char* name, const char* vs, const char* ps)
{
	if (Shaders.size() <= (size_t)i)
	{
		Shaders.resize((size_t)i + 1);
		AlphaTestShaders.resize((size_t)i + 1);
	}

	Shaders[i].Setup(name, vs, ps, false);
	AlphaTestShaders[i].Setup(name, vs, ps, true);
}

void GLShaderManager::ReleaseResources()
{
	for (size_t i = 0; i < Shaders.size(); i++)
	{
		Shaders[i].ReleaseResources();
		AlphaTestShaders[i].ReleaseResources();
	}
}
